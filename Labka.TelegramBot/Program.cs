using System.Text.Encodings.Web;
using System.Text.Unicode;
using Labka.Client.Services;

namespace Labka.TelegramBot;

public static class BotHost
{
    public static void Main(string[] args)
    {
        var baseWwwRoot = Path.Combine(AppContext.BaseDirectory, "wwwroot");
        var cwdWwwRoot = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
        var projectWwwRoot = Path.Combine(Directory.GetCurrentDirectory(), "Labka.TelegramBot", "wwwroot");

        var resolvedWebRoot = Directory.Exists(baseWwwRoot)
            ? baseWwwRoot
            : Directory.Exists(cwdWwwRoot)
                ? cwdWwwRoot
                : projectWwwRoot;

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ContentRootPath = AppContext.BaseDirectory,
            WebRootPath = resolvedWebRoot
        });

        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")) &&
            !args.Any(a => a.StartsWith("--urls", StringComparison.OrdinalIgnoreCase)))
        {
            builder.WebHost.UseUrls("http://localhost:5088");
        }

        var apiBaseUrl = Environment.GetEnvironmentVariable("API_BASE_URL") ?? "http://localhost:5052/";
        if (!apiBaseUrl.EndsWith('/'))
        {
            apiBaseUrl += "/";
        }

        var botToken = Environment.GetEnvironmentVariable("TELEGRAM_BOT_TOKEN")?.Trim();
        var hasTelegramToken = !string.IsNullOrWhiteSpace(botToken);

        builder.Services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.Encoder = JavaScriptEncoder.Create(UnicodeRanges.BasicLatin, UnicodeRanges.Cyrillic);
        });

        builder.Services.AddSingleton(_ =>
        {
            var http = new HttpClient
            {
                BaseAddress = new Uri(apiBaseUrl),
                Timeout = TimeSpan.FromSeconds(10)
            };
            return new EnergyApiClient(http);
        });

        builder.Services.AddSingleton<EnergyTelegramBotHandler>();

        if (hasTelegramToken)
        {
            builder.Services.AddHostedService(sp => new TelegramLongPollingWorker(
                botToken!,
                sp.GetRequiredService<EnergyTelegramBotHandler>(),
                sp.GetRequiredService<ILogger<TelegramLongPollingWorker>>()));
        }

        var app = builder.Build();

        app.UseDefaultFiles();
        app.UseStaticFiles();

        app.MapGet("/api/bot/status", () => Results.Ok(new
        {
            mode = hasTelegramToken ? "telegram+local-ui" : "local-ui",
            apiBaseUrl,
            telegramActive = hasTelegramToken
        }));

        app.MapPost("/api/bot/message", async (
            BotMessageRequest request,
            EnergyTelegramBotHandler handler,
            CancellationToken ct) =>
        {
            var chatId = request.ChatId == 0 ? 1L : request.ChatId;
            var reply = await handler.HandleTextAsync(chatId, request.Text, ct);
            return Results.Ok(reply);
        });

        app.MapPost("/api/bot/callback", async (
            BotCallbackRequest request,
            EnergyTelegramBotHandler handler,
            CancellationToken ct) =>
        {
            var chatId = request.ChatId == 0 ? 1L : request.ChatId;
            var reply = await handler.HandleCallbackAsync(chatId, request.Data, ct);
            return Results.Ok(reply);
        });

        app.Run();
    }
}

public sealed record BotMessageRequest(long ChatId, string? Text);

public sealed record BotCallbackRequest(long ChatId, string? Data);
