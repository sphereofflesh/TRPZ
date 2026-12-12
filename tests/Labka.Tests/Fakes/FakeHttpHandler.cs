using System.Net;
using System.Text;

namespace Labka.Tests.Fakes;

/// <summary>
/// Тестовий замінник HttpMessageHandler для перевірки клієнтського фасаду без запуску сервера.
/// </summary>
public sealed class FakeHttpHandler : HttpMessageHandler
{
    private readonly HttpStatusCode _statusCode;
    private readonly string _responseJson;

    public FakeHttpHandler(HttpStatusCode statusCode, string responseJson)
    {
        _statusCode = statusCode;
        _responseJson = responseJson;
    }

    public HttpMethod? RequestMethod { get; private set; }
    public Uri? RequestUri { get; private set; }
    public string? RequestBody { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        RequestMethod = request.Method;
        RequestUri = request.RequestUri;
        RequestBody = request.Content is not null
            ? await request.Content.ReadAsStringAsync(cancellationToken)
            : null;

        return new HttpResponseMessage(_statusCode)
        {
            Content = new StringContent(_responseJson, Encoding.UTF8, "application/json")
        };
    }
}
