using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Labka.TelegramBot;

/// <summary>
/// Фоновий long-polling сервіс офіційного Telegram Bot API.
/// Запускається лише якщо задано змінну середовища TELEGRAM_BOT_TOKEN.
/// </summary>
public sealed class TelegramLongPollingWorker : BackgroundService
{
    private readonly string _token;
    private readonly EnergyTelegramBotHandler _handler;
    private readonly ILogger<TelegramLongPollingWorker> _logger;
    private readonly HttpClient _telegramHttp;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public TelegramLongPollingWorker(
        string token,
        EnergyTelegramBotHandler handler,
        ILogger<TelegramLongPollingWorker> logger)
    {
        _token = token;
        _handler = handler;
        _logger = logger;
        _telegramHttp = new HttpClient
        {
            BaseAddress = new Uri($"https://api.telegram.org/bot{token}/"),
            Timeout = TimeSpan.FromSeconds(40)
        };
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (string.IsNullOrWhiteSpace(_token))
        {
            return;
        }

        _logger.LogInformation("Telegram Bot long-polling активовано.");
        long offset = 0;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var url = $"getUpdates?timeout=25&offset={offset}";
                using var response = await _telegramHttp.GetAsync(url, stoppingToken);
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Telegram getUpdates повернув код {StatusCode}", response.StatusCode);
                    await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
                    continue;
                }

                var payload = await response.Content.ReadFromJsonAsync<TgUpdatesEnvelope>(JsonOptions, stoppingToken);
                if (payload?.Ok != true || payload.Result is null)
                {
                    continue;
                }

                foreach (var update in payload.Result)
                {
                    offset = Math.Max(offset, update.UpdateId + 1);
                    await ProcessUpdateAsync(update, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Помилка циклу опитування Telegram Bot API");
                await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
            }
        }
    }

    private async Task ProcessUpdateAsync(TgUpdate update, CancellationToken ct)
    {
        if (update.CallbackQuery is { } cb && cb.Message is { } cbMsg)
        {
            var reply = await _handler.HandleCallbackAsync(cbMsg.Chat.Id, cb.Data, ct);
            await _telegramHttp.PostAsJsonAsync("answerCallbackQuery", new { callback_query_id = cb.Id }, ct);
            await SendReplyAsync(cbMsg.Chat.Id, reply, ct);
            return;
        }

        if (update.Message is { } msg && !string.IsNullOrWhiteSpace(msg.Text))
        {
            var reply = await _handler.HandleTextAsync(msg.Chat.Id, msg.Text, ct);
            await SendReplyAsync(msg.Chat.Id, reply, ct);
        }
    }

    private async Task SendReplyAsync(long chatId, BotReply reply, CancellationToken ct)
    {
        var keyboard = reply.Buttons
            .Select(row => row.Select(b => new { text = b.Text, callback_data = b.CallbackData }).ToArray())
            .ToArray();

        var body = new
        {
            chat_id = chatId,
            text = reply.Text,
            reply_markup = new { inline_keyboard = keyboard }
        };

        using var response = await _telegramHttp.PostAsJsonAsync("sendMessage", body, ct);
        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(ct);
            _logger.LogWarning("Telegram sendMessage завершився з {Status}: {Body}", response.StatusCode, errorBody);
        }
    }

    private sealed record TgUpdatesEnvelope(
        [property: JsonPropertyName("ok")] bool Ok,
        [property: JsonPropertyName("result")] List<TgUpdate>? Result);

    private sealed record TgUpdate(
        [property: JsonPropertyName("update_id")] long UpdateId,
        [property: JsonPropertyName("message")] TgMessage? Message,
        [property: JsonPropertyName("callback_query")] TgCallbackQuery? CallbackQuery);

    private sealed record TgMessage(
        [property: JsonPropertyName("chat")] TgChat Chat,
        [property: JsonPropertyName("text")] string? Text);

    private sealed record TgChat(
        [property: JsonPropertyName("id")] long Id);

    private sealed record TgCallbackQuery(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("data")] string? Data,
        [property: JsonPropertyName("message")] TgMessage? Message);
}
