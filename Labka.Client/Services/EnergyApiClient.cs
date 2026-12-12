using System.Net.Http.Json;

namespace Labka.Client.Services;

/// <summary>
/// Фасад для взаємодії консольного клієнта з REST API обліку енергоресурсів.
/// Інкапсулює формування маршрутів, HTTP-запити та розбір JSON-відповідей.
/// </summary>
public sealed class EnergyApiClient
{
    private readonly HttpClient _http;

    public EnergyApiClient(HttpClient httpClient)
    {
        _http = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
    }

    public Task<ApiResponse> GetAllMetersAsync(CancellationToken ct = default)
        => SendGetAsync("api/meters", ct);

    public Task<ApiResponse> SearchMetersAsync(
        string? search = null,
        string? type = null,
        string? status = null,
        CancellationToken ct = default)
    {
        var queryParams = new List<string>();
        if (!string.IsNullOrEmpty(search))
        {
            queryParams.Add($"search={Uri.EscapeDataString(search)}");
        }

        if (!string.IsNullOrEmpty(type))
        {
            queryParams.Add($"type={Uri.EscapeDataString(type)}");
        }

        if (!string.IsNullOrEmpty(status))
        {
            queryParams.Add($"status={Uri.EscapeDataString(status)}");
        }

        var url = queryParams.Count > 0
            ? $"api/meters?{string.Join("&", queryParams)}"
            : "api/meters";

        return SendGetAsync(url, ct);
    }

    public Task<ApiResponse> RegisterMeterAsync(
        string serialNumber,
        string type,
        string location,
        decimal coefficient,
        DateTimeOffset installedAt,
        string? notes = null,
        CancellationToken ct = default)
    {
        var request = new
        {
            serialNumber,
            type,
            location,
            coefficient,
            installedAt,
            notes = string.IsNullOrWhiteSpace(notes) ? null : notes
        };

        return SendPostAsync("api/meters", request, ct);
    }

    public Task<ApiResponse> SubmitReadingAsync(
        Guid meterId,
        DateTimeOffset recordedAt,
        decimal value,
        CancellationToken ct = default)
    {
        var request = new { recordedAt, value };
        return SendPostAsync($"api/meters/{meterId}/readings", request, ct);
    }

    public Task<ApiResponse> GetReadingsAsync(Guid meterId, CancellationToken ct = default)
        => SendGetAsync($"api/meters/{meterId}/readings", ct);

    public Task<ApiResponse> CalculateConsumptionAsync(
        Guid meterId,
        string from,
        string to,
        CancellationToken ct = default)
    {
        var route = $"api/meters/{meterId}/consumption?from={Uri.EscapeDataString(from)}&to={Uri.EscapeDataString(to)}";
        return SendGetAsync(route, ct);
    }

    public Task<ApiResponse> DecommissionMeterAsync(
        Guid meterId,
        string reason = "Планова заміна",
        CancellationToken ct = default)
        => SendPostAsync($"api/meters/{meterId}/decommission", new { reason }, ct);

    public Task<ApiResponse> SuspendMeterAsync(
        Guid meterId,
        string actNumber,
        string reason,
        int plannedDays,
        CancellationToken ct = default)
    {
        var request = new { ActNumber = actNumber, Reason = reason, PlannedDays = plannedDays };
        return SendPostAsync($"api/meters/{meterId}/suspend", request, ct);
    }

    public Task<ApiResponse> RestoreMeterAsync(
        Guid meterId,
        string actNumber,
        string reason,
        CancellationToken ct = default)
    {
        var request = new { ActNumber = actNumber, Reason = reason };
        return SendPostAsync($"api/meters/{meterId}/restore", request, ct);
    }

    public Task<ApiResponse> GetMaintenanceLogsAsync(Guid meterId, CancellationToken ct = default)
        => SendGetAsync($"api/meters/{meterId}/maintenance", ct);

    public Task<ApiResponse> GetSummaryAsync(string? type = null, CancellationToken ct = default)
    {
        var route = string.IsNullOrWhiteSpace(type)
            ? "api/meters/summary"
            : $"api/meters/summary?type={Uri.EscapeDataString(type.Trim())}";

        return SendGetAsync(route, ct);
    }

    private async Task<ApiResponse> SendGetAsync(string relativeUrl, CancellationToken ct)
    {
        using var response = await _http.GetAsync(relativeUrl, ct);
        return await ReadResponseAsync(response, ct);
    }

    private async Task<ApiResponse> SendPostAsync<TRequest>(string relativeUrl, TRequest payload, CancellationToken ct)
    {
        using var response = await _http.PostAsJsonAsync(relativeUrl, payload, ct);
        return await ReadResponseAsync(response, ct);
    }

    private static async Task<ApiResponse> ReadResponseAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var content = await response.Content.ReadAsStringAsync(ct);
        return ApiResponse.FromHttp(response.StatusCode, response.IsSuccessStatusCode, content);
    }
}
