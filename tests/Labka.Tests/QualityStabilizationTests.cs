using System.Net;
using System.Net.Http.Json;
using Labka.Contracts;
using Labka.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Labka.Tests;

[Collection("EnergyApiCollection")]
public sealed class QualityStabilizationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public QualityStabilizationTests(WebApplicationFactory<Program> factory)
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
    public async Task RegisterMeter_NotesExceeding500Chars_Returns400InvalidNotes()
    {
        ResetStore();

        var request = new RegisterMeterRequest(
            SerialNumber: "EL-NOTES-501",
            Type: "Електроенергія",
            Location: "кв. 10",
            Notes: new string('N', 501));

        var response = await _client.PostAsJsonAsync("/api/meters", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(error);
        Assert.Equal("invalid_notes", error!.Code);
    }

    [Fact]
    public async Task DecommissionMeter_NotFoundAndAlreadyDecommissioned_ReturnExpectedErrors()
    {
        ResetStore();

        var missingId = Guid.NewGuid();
        var missingRes = await _client.PostAsJsonAsync($"/api/meters/{missingId}/decommission", new { });
        Assert.Equal(HttpStatusCode.NotFound, missingRes.StatusCode);
        var missingErr = await missingRes.Content.ReadFromJsonAsync<ApiError>();
        Assert.Equal("meter_not_found", missingErr!.Code);

        var meterId = InMemoryEnergyStore.DefaultMeterId;
        var firstRes = await _client.PostAsJsonAsync($"/api/meters/{meterId}/decommission", new { });
        Assert.Equal(HttpStatusCode.OK, firstRes.StatusCode);

        var secondRes = await _client.PostAsJsonAsync($"/api/meters/{meterId}/decommission", new { });
        Assert.Equal(HttpStatusCode.Conflict, secondRes.StatusCode);
        var secondErr = await secondRes.Content.ReadFromJsonAsync<ApiError>();
        Assert.Equal("already_decommissioned", secondErr!.Code);
    }

    [Fact]
    public async Task GetReadings_With100Entries_ReturnsAllInChronologicalOrder()
    {
        ResetStore();
        var meterId = InMemoryEnergyStore.DefaultMeterId;
        var start = DateTimeOffset.Parse("2026-01-01T00:00:00Z", System.Globalization.CultureInfo.InvariantCulture);

        for (int i = 0; i < 100; i++)
        {
            var req = new SubmitReadingRequest(start.AddHours(i), 1000m + i * 2.5m);
            var postRes = await _client.PostAsJsonAsync($"/api/meters/{meterId}/readings", req);
            Assert.Equal(HttpStatusCode.Created, postRes.StatusCode);
        }

        var history = await _client.GetFromJsonAsync<List<MeterReadingDto>>($"/api/meters/{meterId}/readings");

        Assert.NotNull(history);
        Assert.Equal(100, history!.Count);
        Assert.Equal(1000m, history[0].Value);
        Assert.Equal(1247.5m, history[^1].Value);
        for (int i = 1; i < history.Count; i++)
        {
            Assert.True(history[i].RecordedAt > history[i - 1].RecordedAt);
        }
    }
}
