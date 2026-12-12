using Labka.Client.Services;
using Labka.Services;
using Labka.TelegramBot;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Labka.Tests;

[Collection("EnergyApiCollection")]
public class TelegramBotHandlerTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public TelegramBotHandlerTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private EnergyTelegramBotHandler CreateBotHandler(bool resetStore = true)
    {
        if (resetStore)
        {
            using var scope = _factory.Services.CreateScope();
            scope.ServiceProvider.GetRequiredService<IEnergyStore>().Reset();
        }

        var apiClient = new EnergyApiClient(_factory.CreateClient());
        return new EnergyTelegramBotHandler(apiClient);
    }

    [Fact]
    public async Task StartCommand_ReturnsMainMenuKeyboard()
    {
        var bot = CreateBotHandler();

        var reply = await bot.HandleTextAsync(101, "/start");

        Assert.Contains("Telegram-бот", reply.Text);
        var allCallbacks = reply.Buttons.SelectMany(r => r).Select(b => b.CallbackData).ToList();
        Assert.Contains("menu:summary", allCallbacks);
        Assert.Contains("menu:meters", allCallbacks);
        Assert.Contains("menu:register", allCallbacks);
        Assert.Contains("menu:reading", allCallbacks);
    }

    [Fact]
    public async Task SummaryAndMetersCallbacks_ReturnLiveServerData()
    {
        var bot = CreateBotHandler();

        var summaryReply = await bot.HandleCallbackAsync(102, "menu:summary");
        Assert.Contains("Системне зведення", summaryReply.Text);
        Assert.Contains("EL-2026-001", summaryReply.Text);

        var metersReply = await bot.HandleCallbackAsync(102, "menu:meters");
        Assert.Contains("Перелік лічильників", metersReply.Text);
        Assert.Contains("EL-2026-001", metersReply.Text);
    }

    [Fact]
    public async Task InteractiveRegisterAndReadingFlow_PersistsAndRejectsDuplicate()
    {
        var bot = CreateBotHandler();
        const long chatId = 202;

        var step1 = await bot.HandleCallbackAsync(chatId, "menu:register");
        Assert.Contains("крок 1/4", step1.Text);

        var step2 = await bot.HandleTextAsync(chatId, "TG-BOT-900");
        Assert.Contains("тип ресурсу", step2.Text);

        var step3 = await bot.HandleCallbackAsync(chatId, "regtype:Електроенергія");
        Assert.Contains("місце встановлення", step3.Text);

        var step4 = await bot.HandleTextAsync(chatId, "кв. 55");
        Assert.Contains("тарифний коефіцієнт", step4.Text);

        var done = await bot.HandleTextAsync(chatId, "1.5");
        Assert.Contains("Лічильник зареєстровано", done.Text);
        Assert.Contains("TG-BOT-900", done.Text);

        // Перевірка обробки дубліката через бот
        await bot.HandleCallbackAsync(chatId, "menu:register");
        await bot.HandleTextAsync(chatId, "TG-BOT-900");
        await bot.HandleCallbackAsync(chatId, "regtype:Електроенергія");
        await bot.HandleTextAsync(chatId, "кв. 55");
        var duplicateReply = await bot.HandleTextAsync(chatId, "1.0");
        Assert.Contains("409", duplicateReply.Text);
        Assert.Contains("duplicate_serial_number", duplicateReply.Text);

        // Внесення показника через вибір лічильника кнопкою
        var picker = await bot.HandleCallbackAsync(chatId, "menu:reading");
        var tgButton = picker.Buttons.SelectMany(r => r).First(b => b.Text.Contains("TG-BOT-900"));
        var askValue = await bot.HandleCallbackAsync(chatId, tgButton.CallbackData);
        Assert.Contains("значення показника", askValue.Text);

        var savedReading = await bot.HandleTextAsync(chatId, "250");
        Assert.Contains("Показник збережено", savedReading.Text);
        Assert.Contains("250", savedReading.Text);
    }
}
