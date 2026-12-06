using System.Net;
using System.Net.Http.Json;
using Labka.Contracts;
using Labka.Data;
using Labka.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Labka.Tests;

[Collection("EnergyApiCollection")]
public sealed class SystemSummaryTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public SystemSummaryTests(WebApplicationFactory<Program> factory)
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
    public async Task GetSummary_AggregatesMetersByStatusConsumptionAndTypeFilter()
    {
        ResetStore();

        var gasRes = await _client.PostAsJsonAsync("/api/meters", new RegisterMeterRequest(
            "GAS-SUM-01",
            "Газ",
            "кв. 12",
            Coefficient: 2.0m));
        gasRes.EnsureSuccessStatusCode();
        var gasMeter = await gasRes.Content.ReadFromJsonAsync<MeterDto>();
        Assert.NotNull(gasMeter);

        var r1 = await _client.PostAsJsonAsync(
            $"/api/meters/{gasMeter!.Id}/readings",
            new SubmitReadingRequest(DateTimeOffset.Parse("2026-06-01T00:00:00Z"), 100m));
        Assert.Equal(HttpStatusCode.Created, r1.StatusCode);

        var r2 = await _client.PostAsJsonAsync(
            $"/api/meters/{gasMeter.Id}/readings",
            new SubmitReadingRequest(DateTimeOffset.Parse("2026-07-01T00:00:00Z"), 115m));
        Assert.Equal(HttpStatusCode.Created, r2.StatusCode);

        var suspendDefault = await _client.PostAsJsonAsync(
            $"/api/meters/{EnergyDbContext.DefaultMeterId}/suspend",
            new SuspendMeterRequest("ACT-SUM-01", "Повірка", 14));
        Assert.Equal(HttpStatusCode.OK, suspendDefault.StatusCode);

        var summaryRes = await _client.GetAsync("/api/meters/summary");
        Assert.Equal(HttpStatusCode.OK, summaryRes.StatusCode);
        var summary = await summaryRes.Content.ReadFromJsonAsync<SystemSummaryDto>();

        Assert.NotNull(summary);
        Assert.Equal(2, summary!.TotalMeters);
        Assert.Equal(1, summary.ActiveMeters);
        Assert.Equal(1, summary.SuspendedMeters);
        Assert.Equal(0, summary.DecommissionedMeters);
        Assert.Equal(2, summary.TotalReadings);

        var gasItem = Assert.Single(summary.Meters, m => m.MeterId == gasMeter.Id);
        Assert.Equal(2, gasItem.ReadingsCount);
        Assert.Equal(115m, gasItem.LatestValue);
        Assert.Equal(30m, gasItem.TotalConsumption); // (115 - 100) * 2.0

        var filteredRes = await _client.GetAsync("/api/meters/summary?type=%D0%93%D0%B0%D0%B7");
        Assert.Equal(HttpStatusCode.OK, filteredRes.StatusCode);
        var filtered = await filteredRes.Content.ReadFromJsonAsync<SystemSummaryDto>();
        Assert.NotNull(filtered);
        Assert.Equal(1, filtered!.TotalMeters);
        Assert.Single(filtered.Meters);
        Assert.Equal("GAS-SUM-01", filtered.Meters[0].SerialNumber);
    }

    [Fact]
    public async Task GetSummary_TooLongTypeFilter_Returns400InvalidFilter()
    {
        ResetStore();
        var tooLongType = new string('X', 65);

        var res = await _client.GetAsync($"/api/meters/summary?type={tooLongType}");

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var err = await res.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(err);
        Assert.Equal("invalid_filter", err!.Code);
    }
}
