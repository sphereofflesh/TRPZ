using System.Net;
using System.Text.Json;
using Labka.Client.Services;
using Labka.Tests.Fakes;
using Xunit;

namespace Labka.Tests;

public sealed class EnergyApiClientTests
{
    private static EnergyApiClient CreateClient(FakeHttpHandler handler)
    {
        var http = new HttpClient(handler)
        {
            BaseAddress = new Uri("http://localhost:5052/")
        };
        return new EnergyApiClient(http);
    }

    [Fact]
    public async Task GetAllMetersAsync_SendsGetToExpectedRouteAndParsesPrettyJson()
    {
        var handler = new FakeHttpHandler(
            HttpStatusCode.OK,
            "[{\"id\":\"11111111-1111-4111-8111-111111111111\",\"serialNumber\":\"EL-2026-001\"}]");
        var facade = CreateClient(handler);

        var result = await facade.GetAllMetersAsync();

        Assert.Equal(HttpMethod.Get, handler.RequestMethod);
        Assert.Equal("http://localhost:5052/api/meters", handler.RequestUri?.ToString());
        Assert.True(result.IsSuccess);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        Assert.Null(result.Warning);
        Assert.Contains("EL-2026-001", result.PrettyBody);
    }

    [Fact]
    public async Task SearchMetersAsync_BuildsQueryParametersAndEscapesUnicode()
    {
        var handler = new FakeHttpHandler(HttpStatusCode.OK, "[]");
        var facade = CreateClient(handler);

        var result = await facade.SearchMetersAsync(search: "кухні", type: "Газ", status: "Active");

        Assert.Equal(HttpMethod.Get, handler.RequestMethod);
        Assert.Contains("search=", handler.RequestUri?.Query);
        Assert.Contains("type=", handler.RequestUri?.Query);
        Assert.Contains("status=Active", handler.RequestUri?.Query);
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task SubmitReadingAsync_WhenServerReturnsConflict_PreservesErrorStatusAndBody()
    {
        var meterId = Guid.Parse("11111111-1111-4111-8111-111111111111");
        var handler = new FakeHttpHandler(
            HttpStatusCode.Conflict,
            "{\"code\":\"meter_suspended\",\"message\":\"Лічильник призупинено на повірку.\"}");
        var facade = CreateClient(handler);

        var result = await facade.SubmitReadingAsync(
            meterId,
            DateTimeOffset.Parse("2026-06-01T00:00:00Z"),
            1250m);

        Assert.Equal(HttpMethod.Post, handler.RequestMethod);
        Assert.Equal($"http://localhost:5052/api/meters/{meterId}/readings", handler.RequestUri?.ToString());
        Assert.Contains("1250", handler.RequestBody);
        Assert.False(result.IsSuccess);
        Assert.Equal(HttpStatusCode.Conflict, result.StatusCode);
        Assert.Contains("meter_suspended", result.PrettyBody);
    }

    [Fact]
    public async Task SuspendMeterAsync_ExtractsWarningIntoApiResponse()
    {
        var meterId = Guid.Parse("11111111-1111-4111-8111-111111111111");
        var handler = new FakeHttpHandler(
            HttpStatusCode.OK,
            "{\"success\":true,\"warning\":\"Увага: плановий термін повірки (45 дн.) перевищує стандартні 30 днів.\"}");
        var facade = CreateClient(handler);

        var result = await facade.SuspendMeterAsync(meterId, "ACT-2026-45", "Планова повірка", 45);

        Assert.Equal(HttpMethod.Post, handler.RequestMethod);
        Assert.Equal($"http://localhost:5052/api/meters/{meterId}/suspend", handler.RequestUri?.ToString());
        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Warning);
        Assert.Contains("45 дн.", result.Warning);

        using var sentDoc = JsonDocument.Parse(handler.RequestBody!);
        Assert.Equal("ACT-2026-45", sentDoc.RootElement.GetProperty("actNumber").GetString());
        Assert.Equal(45, sentDoc.RootElement.GetProperty("plannedDays").GetInt32());
    }

    [Fact]
    public async Task GetSummaryAsync_SendsSummaryRequestWithOptionalTypeFilterAndHandlesError()
    {
        var okHandler = new FakeHttpHandler(
            HttpStatusCode.OK,
            "{\"totalMeters\":2,\"activeMeters\":1,\"suspendedMeters\":1,\"decommissionedMeters\":0,\"totalReadings\":3}");
        var okFacade = CreateClient(okHandler);

        var okResult = await okFacade.GetSummaryAsync("Електроенергія");

        Assert.Equal(HttpMethod.Get, okHandler.RequestMethod);
        Assert.StartsWith("http://localhost:5052/api/meters/summary?type=", okHandler.RequestUri?.ToString());
        Assert.True(okResult.IsSuccess);
        Assert.Contains("\"totalMeters\": 2", okResult.PrettyBody);

        var badHandler = new FakeHttpHandler(
            HttpStatusCode.BadRequest,
            "{\"code\":\"invalid_filter\",\"message\":\"Тип ресурсу для фільтрації не може перевищувати 64 символи.\"}");
        var badFacade = CreateClient(badHandler);

        var badResult = await badFacade.GetSummaryAsync();

        Assert.Equal("http://localhost:5052/api/meters/summary", badHandler.RequestUri?.ToString());
        Assert.False(badResult.IsSuccess);
        Assert.Equal(HttpStatusCode.BadRequest, badResult.StatusCode);
        Assert.Contains("invalid_filter", badResult.PrettyBody);
    }

    [Fact]
    public async Task RegisterMeterAsync_WhenServerReturnsDuplicateSerialConflict_Preserves409AndPayload()
    {
        var handler = new FakeHttpHandler(
            HttpStatusCode.Conflict,
            "{\"code\":\"duplicate_serial_number\",\"message\":\"Лічильник із серійним номером 'EL-2026-001' уже зареєстрований.\"}");
        var facade = CreateClient(handler);

        var result = await facade.RegisterMeterAsync(
            "EL-2026-001",
            "Електроенергія",
            "кв. 1",
            1.0m,
            DateTimeOffset.Parse("2026-12-01T00:00:00Z"));

        Assert.Equal(HttpMethod.Post, handler.RequestMethod);
        Assert.Equal("http://localhost:5052/api/meters", handler.RequestUri?.ToString());
        Assert.Contains("EL-2026-001", handler.RequestBody);
        Assert.False(result.IsSuccess);
        Assert.Equal(HttpStatusCode.Conflict, result.StatusCode);
        Assert.Contains("duplicate_serial_number", result.PrettyBody);
    }
}
