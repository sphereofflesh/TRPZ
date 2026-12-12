using System.Net;
using System.Net.Http.Json;
using Labka.Contracts;
using Labka.Data;
using Labka.Models;
using Labka.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Labka.Tests;

[Collection("EnergyApiCollection")]
public sealed class MaintenanceServiceTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public MaintenanceServiceTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task SuspendAsync_ControlledTriggerFailure_RollsBackMeterStatusAndLog()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<EnergyDbContext>()
            .UseSqlite(connection)
            .Options;

        var meterId = Guid.NewGuid();

        await using (var setup = new EnergyDbContext(options))
        {
            await setup.Database.EnsureCreatedAsync();
            setup.Meters.Add(new Meter
            {
                Id = meterId,
                SerialNumber = "TRIGGER-TEST-01",
                Type = "Електроенергія",
                Location = "тестова локація",
                Status = MeterStatus.Active,
                InstalledAt = DateTimeOffset.UtcNow,
                Coefficient = 1.0m,
                Notes = "Тест тригера"
            });
            await setup.SaveChangesAsync();
        }

        using (var triggerContext = new EnergyDbContext(options))
        {
            var triggerSql = @"
                CREATE TRIGGER test_reject_detail
                BEFORE INSERT ON MaintenanceLogs
                BEGIN
                    SELECT RAISE(ABORT, 'controlled failure');
                END;";
            await triggerContext.Database.ExecuteSqlRawAsync(triggerSql);
        }

        // Expect exception from SaveChangesAsync due to trigger, verify rollback via state
        using (var actionContext = new EnergyDbContext(options))
        {
            var maintenanceService = new MaintenanceService(actionContext);
            var request = new SuspendMeterRequest("ACT-2026-TRIGGER", "Тест тригера", 14);

            var exception = await Assert.ThrowsAsync<DbUpdateException>(async () =>
                await maintenanceService.SuspendAsync(meterId, request));
            var fullMsg = exception.ToString();
            Assert.Contains("controlled failure", fullMsg, StringComparison.OrdinalIgnoreCase);
        }

        // Verify meter status rolled back to Active (no Suspend)
        await using (var verifyStatus = new EnergyDbContext(options))
        {
            var meter = await verifyStatus.Meters
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.Id == meterId);
            Assert.NotNull(meter);
            Assert.Equal(MeterStatus.Active, meter!.Status);
        }

        // Verify no maintenance log created
        await using (var verifyLogs = new EnergyDbContext(options))
        {
            var logsCount = await verifyLogs.MaintenanceLogs
                .AsNoTracking()
                .CountAsync(l => l.MeterId == meterId);
            Assert.Equal(0, logsCount);
        }

        using (var dropContext = new EnergyDbContext(options))
        {
            await dropContext.Database.ExecuteSqlRawAsync("DROP TRIGGER test_reject_detail;");
        }

        // Successful suspend after trigger removed
        using (var successContext = new EnergyDbContext(options))
        {
            var maintenanceService = new MaintenanceService(successContext);
            var request = new SuspendMeterRequest("ACT-2026-TRIGGER-2", "Тест успішного збереження", 45);
            var result = await maintenanceService.SuspendAsync(meterId, request);

            Assert.True(result.Success);
            Assert.NotNull(result.Meter);
            Assert.Equal("Suspended", result.Meter!.Status);
            Assert.NotNull(result.Log);
            Assert.Equal("Suspend", result.Log!.Action);
            Assert.Equal(45, result.Log.PlannedDays);
            Assert.NotNull(result.Warning);
            Assert.Contains("45", result.Warning);
        }

        await using (var finalVerify = new EnergyDbContext(options))
        {
            var logs = await finalVerify.MaintenanceLogs
                .AsNoTracking()
                .Where(l => l.MeterId == meterId)
                .ToListAsync();
            Assert.Single(logs); // only the successful suspend; failed attempt rolled back // failed trigger attempt + successful suspend
            var suspendLog = logs.FirstOrDefault(l => l.Action == "Suspend");
            Assert.NotNull(suspendLog);
            Assert.Equal(45, suspendLog!.PlannedDays);
        }
    }

    [Fact]
    public async Task Migration_AddMaintenanceLogs_PreservesExistingMetersAndReadings()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var initialOptions = new DbContextOptionsBuilder<EnergyDbContext>()
            .UseSqlite(connection)
            .Options;

        var meterId = EnergyDbContext.DefaultMeterId;
        var readingId = Guid.NewGuid();

        // Apply InitialCreate migration (creates Meters, MeterReadings, seeds DefaultMeterId)
        await using (var setup = new EnergyDbContext(initialOptions))
        {
            await setup.Database.MigrateAsync();
            setup.Readings.Add(new MeterReading
            {
                Id = readingId,
                MeterId = meterId,
                RecordedAt = DateTimeOffset.Parse("2026-06-01T00:00:00Z"),
                Value = 1200m
            });
            await setup.SaveChangesAsync();
        }

        // Apply AddMaintenanceLogs migration
        var migratedOptions = new DbContextOptionsBuilder<EnergyDbContext>()
            .UseSqlite(connection)
            .Options;

        await using (var migrateCtx = new EnergyDbContext(migratedOptions))
        {
            await migrateCtx.Database.MigrateAsync();
        }

        await using (var verify = new EnergyDbContext(migratedOptions))
        {
            var meter = await verify.Meters
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.Id == meterId);
            Assert.NotNull(meter);
            Assert.Equal("EL-2026-001", meter!.SerialNumber);
            Assert.Equal(MeterStatus.Active, meter.Status);

            var readings = await verify.Readings
                .AsNoTracking()
                .Where(r => r.MeterId == meterId)
                .OrderBy(r => r.RecordedAt)
                .ToListAsync();
            Assert.Single(readings);
            Assert.Equal(readingId, readings[0].Id);
            Assert.Equal(1200m, readings[0].Value);
        }
    }

    [Fact]
    public async Task MaintenanceEndpoints_SuspendBlocksReadingsAndRestoreAllowsThem()
    {
        var serial = $"EP-{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";

        var regReq = new RegisterMeterRequest(
            SerialNumber: serial,
            Type: "Електроенергія",
            Location: "вул. Тестова, 1",
            InstalledAt: DateTimeOffset.UtcNow,
            Coefficient: 1.0m,
            Notes: "Тест призупинення"
        );

        var regRes = await _client.PostAsJsonAsync("/api/meters", regReq);
        Assert.Equal(HttpStatusCode.Created, regRes.StatusCode);
        var meter = await regRes.Content.ReadFromJsonAsync<MeterDto>();
        var meterId = meter!.Id;

        var suspendReq = new SuspendMeterRequest(
            ActNumber: "ACT-2026-001",
            Reason: "Планова повірка",
            PlannedDays: 14
        );

        var suspendRes = await _client.PostAsJsonAsync($"/api/meters/{meterId}/suspend", suspendReq);
        Assert.Equal(HttpStatusCode.OK, suspendRes.StatusCode);
        var suspendResult = await suspendRes.Content.ReadFromJsonAsync<MaintenanceOperationResult>();
        Assert.True(suspendResult!.Success);
        Assert.Equal("Suspended", suspendResult.Meter!.Status);
        Assert.NotNull(suspendResult.Log);
        Assert.Equal("ACT-2026-001", suspendResult.Log!.ActNumber);

        var readingReq = new SubmitReadingRequest(
            RecordedAt: DateTimeOffset.UtcNow.AddDays(1),
            Value: 1250m
        );

        var readingRes = await _client.PostAsJsonAsync($"/api/meters/{meterId}/readings", readingReq);
        Assert.Equal(HttpStatusCode.Conflict, readingRes.StatusCode);
        var readingErr = await readingRes.Content.ReadFromJsonAsync<ApiError>();
        Assert.Equal("meter_suspended", readingErr!.Code);

        var restoreReq = new RestoreMeterRequest(
            ActNumber: "ACT-2026-002",
            Reason: "Повірку завершено"
        );

        var restoreRes = await _client.PostAsJsonAsync($"/api/meters/{meterId}/restore", restoreReq);
        Assert.Equal(HttpStatusCode.OK, restoreRes.StatusCode);
        var restoreResult = await restoreRes.Content.ReadFromJsonAsync<MaintenanceOperationResult>();
        Assert.True(restoreResult!.Success);
        Assert.Equal("Active", restoreResult.Meter!.Status);
        Assert.NotNull(restoreResult.Log);
        Assert.Equal("Restore", restoreResult.Log!.Action);

        var readingAfterRestore = await _client.PostAsJsonAsync($"/api/meters/{meterId}/readings", readingReq);
        Assert.Equal(HttpStatusCode.Created, readingAfterRestore.StatusCode);

        var logsRes = await _client.GetAsync($"/api/meters/{meterId}/maintenance");
        Assert.Equal(HttpStatusCode.OK, logsRes.StatusCode);
        var logs = await logsRes.Content.ReadFromJsonAsync<List<MaintenanceLogDto>>();
        Assert.NotNull(logs);
        Assert.Equal(2, logs!.Count);
        Assert.Equal("Suspend", logs[0].Action);
        Assert.Equal("Restore", logs[1].Action);
    }
}