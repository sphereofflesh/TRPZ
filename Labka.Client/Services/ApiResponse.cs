using System.Net;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;

namespace Labka.Client.Services;

/// <summary>
/// Узагальнений результат звернення клієнтського фасаду до Energy API.
/// </summary>
public sealed record ApiResponse(
    HttpStatusCode StatusCode,
    bool IsSuccess,
    string RawBody,
    string? Warning,
    string PrettyBody)
{
    private static readonly JsonSerializerOptions ReadOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly JsonSerializerOptions PrettyOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.BasicLatin, UnicodeRanges.Cyrillic)
    };

    public T? Deserialize<T>()
    {
        if (string.IsNullOrWhiteSpace(RawBody))
        {
            return default;
        }

        return JsonSerializer.Deserialize<T>(RawBody, ReadOptions);
    }

    public static ApiResponse FromHttp(HttpStatusCode statusCode, bool isSuccess, string content)
    {
        string? warning = null;
        string pretty = content;

        if (!string.IsNullOrWhiteSpace(content))
        {
            try
            {
                using var doc = JsonDocument.Parse(content);
                if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                    doc.RootElement.TryGetProperty("warning", out var warningProp) &&
                    warningProp.ValueKind == JsonValueKind.String &&
                    !string.IsNullOrWhiteSpace(warningProp.GetString()))
                {
                    warning = warningProp.GetString();
                }

                pretty = JsonSerializer.Serialize(doc.RootElement, PrettyOptions);
            }
            catch (JsonException)
            {
                pretty = content;
            }
        }

        return new ApiResponse(statusCode, isSuccess, content, warning, pretty);
    }
}
