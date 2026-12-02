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
public sealed class SqliteEnergyStoreTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public SqliteEnergyStoreTests(WebApplicationFactory<Program> factory)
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

    [Theory]
    [InlineData("2026-07-01T00:00:00Z", 1260, null)]
    [InlineData("2026-07-01T00:00:00Z", 1200, null)]
    [InlineData("2026-06-01T00:00:00Z", 1260, "invalid_date")]
    [InlineData("2026-06-01T03:00:00+03:00", 1260, "invalid_date")]
    [InlineData("2026-05-31T00:00:00Z", 1260, "invalid_date")]
    [InlineData("2026-07-01T00:00:00Z", 1199, "lower_value")]
    public async Task SqliteStore_AddReading_ПеревіряєРезультатТаІсторіюМіжКонтекстами(
        string time, int value, string? expectedCode)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<EnergyDbContext>()
            .UseSqlite(connection)
            .Options;
        var meterId = EnergyDbContext.DefaultMeterId;
        var firstReadingId = Guid.NewGuid();
        await using (var setup = new EnergyDbContext(options))
        {
            await setup.Database.EnsureCreatedAsync();
            setup.Readings.Add(new MeterReading
            {
                Id = firstReadingId,
                MeterId = meterId,
                RecordedAt = DateTimeOffset.Parse("2026-06-01T00:00:00Z"),
                Value = 1200m
            });
            await setup.SaveChangesAsync();
        }

        AcceptReadingResult result;
        await using (var actionContext = new EnergyDbContext(options))
        {
            var store = new SqliteEnergyStore(actionContext);
            result = store.AddReading(meterId, DateTimeOffset.Parse(time), value);
        }

        Assert.Equal(expectedCode, result.Code);
        Assert.Equal(expectedCode is null, result.Accepted);
        await using var verifyContext = new EnergyDbContext(options);
        var rows = await verifyContext.Readings
            .AsNoTracking()
            .Where(r => r.MeterId == meterId)
            .OrderBy(r => r.RecordedAt)
            .ToListAsync();
        Assert.Equal(expectedCode is null ? 2 : 1, rows.Count);
        Assert.Equal(firstReadingId, rows[0].Id);
        Assert.Equal(1200m, rows[0].Value);
        if (expectedCode is null)
        {
            Assert.NotNull(result.Reading);
            Assert.Equal(result.Reading!.Id, rows[1].Id);
            Assert.Equal((decimal)value, rows[1].Value);
        }
        else
        {
            Assert.Null(result.Reading);
        }
    }

    [Fact]
    public async Task SearchMeters_US01_ФільтруєЗаФрагментомТипомТаСтатусом()
    {
        ResetStore();
        var m1 = new RegisterMeterRequest(
            SerialNumber: "GAS-S1-101",
            Type: "Газ",
            Location: "вул. Франка, 12, кв. 5",
            InstalledAt: DateTimeOffset.UtcNow,
            Coefficient: 1.0m,
            Notes: "Лічильник газу на кухні"
        );
        var m2 = new RegisterMeterRequest(
            SerialNumber: "WAT-S1-202",
            Type: "Вода",
            Location: "вул. Франка, 12, кв. 99",
            InstalledAt: DateTimeOffset.UtcNow,
            Coefficient: 1.0m,
            Notes: "Холодна вода стояк 2"
        );
        var res1 = await _client.PostAsJsonAsync("/api/meters", m1);
        var res2 = await _client.PostAsJsonAsync("/api/meters", m2);
        Assert.Equal(HttpStatusCode.Created, res1.StatusCode);
        Assert.Equal(HttpStatusCode.Created, res2.StatusCode);
        var createdWat = await res2.Content.ReadFromJsonAsync<MeterDto>();
        var bySerial = await _client.GetFromJsonAsync<List<MeterDto>>("/api/meters?search=GAS-S1");
        Assert.NotNull(bySerial);
        Assert.Single(bySerial!);
        Assert.Equal("GAS-S1-101", bySerial![0].SerialNumber);
        Assert.Equal("Лічильник газу на кухні", bySerial[0].Notes);
        var byNotes = await _client.GetFromJsonAsync<List<MeterDto>>("/api/meters?search=стояк 2");
        Assert.NotNull(byNotes);
        Assert.Single(byNotes!);
        Assert.Equal("WAT-S1-202", byNotes![0].SerialNumber);
        var byType = await _client.GetFromJsonAsync<List<MeterDto>>("/api/meters?type=Газ");
        Assert.NotNull(byType);
        Assert.Single(byType!);
        Assert.Equal("GAS-S1-101", byType![0].SerialNumber);
        await _client.PostAsJsonAsync($"/api/meters/{createdWat!.Id}/decommission", new { });
        var decommissioned = await _client.GetFromJsonAsync<List<MeterDto>>("/api/meters?status=Decommissioned");
        Assert.NotNull(decommissioned);
        Assert.Single(decommissioned!);
        Assert.Equal("WAT-S1-202", decommissioned![0].SerialNumber);
        var noMatch = await _client.GetFromJsonAsync<List<MeterDto>>("/api/meters?search=NONEXISTENT-XYZ-999");
        Assert.NotNull(noMatch);
        Assert.Empty(noMatch!);
    }

    [Fact]
    public async Task SearchMeters_US01_НекоректнийФільтрПовертає400BadRequest()
    {
        ResetStore();
        var badStatusRes = await _client.GetAsync("/api/meters?status=BrokenMeter");
        Assert.Equal(HttpStatusCode.BadRequest, badStatusRes.StatusCode);
        var err1 = await badStatusRes.Content.ReadFromJsonAsync<ApiError>();
        Assert.Equal("invalid_filter", err1!.Code);
        var longSearch = new string('A', 105);
        var longSearchRes = await _client.GetAsync($"/api/meters?search={longSearch}");
        Assert.Equal(HttpStatusCode.BadRequest, longSearchRes.StatusCode);
        var err2 = await longSearchRes.Content.ReadFromJsonAsync<ApiError>();
        Assert.Equal("invalid_filter", err2!.Code);
    }
}
