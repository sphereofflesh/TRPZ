using System.Net;
using System.Net.Http.Json;
using Labka.Contracts;
using Labka.Data;
using Labka.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Labka.Tests;

[Collection("EnergyApiCollection")]
public sealed class DuplicateSerialDefectTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public DuplicateSerialDefectTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private void ResetStore()
    {
        using var scope = _factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IEnergyStore>();
        store.Reset();
    }

    [Fact]
    public async Task RegisterMeter_DuplicateSerialNumber_IsRejectedWith409AndDoesNotCreateDuplicateInDb()
    {
        ResetStore();

        // Arrange: базовий лічильник EL-2026-001 уже є в базі; передаємо дублікат в іншому регістрі та з пробілами
        var duplicateRequest = new RegisterMeterRequest(
            SerialNumber: " el-2026-001 ",
            Type: "Електроенергія",
            Location: "вул. Шевченка, 10, кв. 99",
            Coefficient: 1.0m);

        // Act
        var response = await _client.PostAsJsonAsync("/api/meters", duplicateRequest);

        // Assert: система повинна відхилити дубль із 409 Conflict і кодом duplicate_serial_number
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(error);
        Assert.Equal("duplicate_serial_number", error!.Code);

        // Перевірка, що в сховищі залишився лише один лічильник із цим серійним номером
        var allMeters = await _client.GetFromJsonAsync<List<MeterDto>>("/api/meters");
        Assert.NotNull(allMeters);
        Assert.Single(allMeters!, m => m.SerialNumber.Equals("EL-2026-001", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task RegisterMeter_DuplicateSerialNumber_OnSeparateSqliteTestDb_LeavesMetersTableUnchanged()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<EnergyDbContext>()
            .UseSqlite(connection)
            .Options;

        await using (var setup = new EnergyDbContext(options))
        {
            await setup.Database.MigrateAsync();
        }

        await using (var actionContext = new EnergyDbContext(options))
        {
            var service = new EnergyService(new SqliteEnergyStore(actionContext));
            var result = service.RegisterMeter(new RegisterMeterRequest(
                SerialNumber: "EL-2026-001",
                Type: "Електроенергія",
                Location: "кв. 55",
                Coefficient: 1.0m));

            Assert.False(result.Success);
            Assert.Equal("duplicate_serial_number", result.ErrorCode);
            Assert.Null(result.Meter);
        }

        await using var verifyContext = new EnergyDbContext(options);
        var meters = await verifyContext.Meters.AsNoTracking().ToListAsync();
        Assert.Single(meters);
        Assert.Equal("EL-2026-001", meters[0].SerialNumber);
    }

    [Theory]
    [InlineData(65, 3, 10, "invalid_serial_number")]
    [InlineData(10, 65, 10, "invalid_type")]
    [InlineData(10, 3, 257, "invalid_location")]
    public async Task RegisterMeter_ExceedingFieldLengths_IsRejectedWith400(
        int serialLen,
        int typeLen,
        int locationLen,
        string expectedCode)
    {
        ResetStore();

        var request = new RegisterMeterRequest(
            SerialNumber: new string('S', serialLen),
            Type: new string('T', typeLen),
            Location: new string('L', locationLen));

        var response = await _client.PostAsJsonAsync("/api/meters", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(error);
        Assert.Equal(expectedCode, error!.Code);
    }
}
