using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using Labka.Client.Services;

namespace Labka.TelegramBot;

/// <summary>
/// Обробник команд і кнопок Telegram-бота для роботи з REST API обліку енергоресурсів.
/// </summary>
public sealed class EnergyTelegramBotHandler
{
    private readonly EnergyApiClient _apiClient;
    private readonly ConcurrentDictionary<long, BotConversationState> _states = new();

    private static readonly BotButton HomeButton = new("🏠 Головне меню", "menu:home");
    private static readonly BotButton CancelButton = new("❌ Скасувати", "menu:cancel");

    public EnergyTelegramBotHandler(EnergyApiClient apiClient)
    {
        _apiClient = apiClient ?? throw new ArgumentNullException(nameof(apiClient));
    }

    public async Task<BotReply> HandleTextAsync(long chatId, string? rawText, CancellationToken ct = default)
    {
        var text = (rawText ?? string.Empty).Trim();
        var state = _states.GetOrAdd(chatId, static _ => new BotConversationState());

        if (string.IsNullOrEmpty(text) ||
            text.Equals("/start", StringComparison.OrdinalIgnoreCase) ||
            text.Equals("/menu", StringComparison.OrdinalIgnoreCase))
        {
            state.Reset();
            return BuildMainMenu();
        }

        if (text.Equals("/cancel", StringComparison.OrdinalIgnoreCase))
        {
            state.Reset();
            return new BotReply("Дію скасовано.", MainMenuKeyboard());
        }

        if (text.Equals("/summary", StringComparison.OrdinalIgnoreCase))
        {
            state.Reset();
            return await ExecuteSafeAsync(() => GetSummaryReplyAsync(ct));
        }

        if (text.Equals("/meters", StringComparison.OrdinalIgnoreCase))
        {
            state.Reset();
            return await ExecuteSafeAsync(() => GetMetersReplyAsync(ct));
        }

        if (text.StartsWith("/search ", StringComparison.OrdinalIgnoreCase))
        {
            state.Reset();
            var query = text[8..].Trim();
            return await ExecuteSafeAsync(() => SearchMetersReplyAsync(query, ct));
        }

        return state.Step switch
        {
            BotFlowStep.RegisterSerial => HandleRegisterSerial(state, text),
            BotFlowStep.RegisterLocation => HandleRegisterLocation(state, text),
            BotFlowStep.RegisterCoefficient => await ExecuteSafeAsync(() => HandleRegisterCoefficientAsync(state, text, ct)),
            BotFlowStep.SubmitReadingValue => await ExecuteSafeAsync(() => HandleSubmitReadingValueAsync(state, text, ct)),
            BotFlowStep.SearchQuery => await ExecuteSafeAsync(() => HandleSearchStepAsync(state, text, ct)),
            BotFlowStep.SuspendAct => HandleSuspendAct(state, text),
            BotFlowStep.SuspendReason => HandleSuspendReason(state, text),
            BotFlowStep.SuspendDays => await ExecuteSafeAsync(() => HandleSuspendDaysAsync(state, text, ct)),
            BotFlowStep.RestoreAct => HandleRestoreAct(state, text),
            BotFlowStep.RestoreReason => await ExecuteSafeAsync(() => HandleRestoreReasonAsync(state, text, ct)),
            _ => new BotReply("Невідома команда. Оберіть потрібну дію кнопками нижче:", MainMenuKeyboard())
        };
    }

    public async Task<BotReply> HandleCallbackAsync(long chatId, string? callbackData, CancellationToken ct = default)
    {
        var data = (callbackData ?? string.Empty).Trim();
        var state = _states.GetOrAdd(chatId, static _ => new BotConversationState());

        if (data == "menu:home")
        {
            state.Reset();
            return BuildMainMenu();
        }

        if (data == "menu:cancel")
        {
            state.Reset();
            return new BotReply("Операцію скасовано.", MainMenuKeyboard());
        }

        if (data == "menu:summary")
        {
            state.Reset();
            return await ExecuteSafeAsync(() => GetSummaryReplyAsync(ct));
        }

        if (data == "menu:meters")
        {
            state.Reset();
            return await ExecuteSafeAsync(() => GetMetersReplyAsync(ct));
        }

        if (data == "menu:register")
        {
            state.Reset();
            state.Step = BotFlowStep.RegisterSerial;
            return new BotReply(
                "🆕 Реєстрація лічильника (крок 1/4)\nВведіть серійний номер (наприклад, EL-2026-205):",
                CancelKeyboard());
        }

        if (data == "menu:search")
        {
            state.Reset();
            state.Step = BotFlowStep.SearchQuery;
            return new BotReply(
                "🔍 Введіть фрагмент серійного номера, локації або примітки (до 100 символів):",
                CancelKeyboard());
        }

        if (data is "menu:reading" or "menu:history" or "menu:consumption" or "menu:maint")
        {
            state.Reset();
            var mode = data[5..];
            return await ExecuteSafeAsync(() => BuildMeterPickerReplyAsync(mode, ct));
        }

        if (data.StartsWith("regtype:", StringComparison.Ordinal) && state.Step == BotFlowStep.RegisterType)
        {
            state.MeterType = data[8..];
            state.Step = BotFlowStep.RegisterLocation;
            return new BotReply(
                $"Тип ресурсу: {state.MeterType}\nКрок 3/4: введіть місце встановлення (наприклад, вул. Шевченка, 10, кв. 24):",
                CancelKeyboard());
        }

        if (data.StartsWith("pick:", StringComparison.Ordinal))
        {
            return await ExecuteSafeAsync(() => HandleMeterPickedAsync(state, data[5..], ct));
        }

        if (data.StartsWith("act:", StringComparison.Ordinal))
        {
            return await ExecuteSafeAsync(() => HandleMaintenanceActionAsync(state, data[4..], ct));
        }

        return BuildMainMenu();
    }

    private static BotReply BuildMainMenu()
    {
        return new BotReply(
            "⚡ Система обліку енергоресурсів ОСББ — Telegram-бот\n" +
            "Оберіть операцію на клавіатурі нижче (або введіть /summary, /meters, /search <запит>):",
            MainMenuKeyboard());
    }

    private static IReadOnlyList<IReadOnlyList<BotButton>> MainMenuKeyboard() =>
    [
        [new("📊 Зведення", "menu:summary"), new("📋 Усі лічильники", "menu:meters")],
        [new("➕ Реєстрація", "menu:register"), new("🔢 Внести показник", "menu:reading")],
        [new("🔍 Пошук", "menu:search"), new("📜 Історія", "menu:history")],
        [new("⚡ Споживання", "menu:consumption"), new("🔧 Повірка / Статус", "menu:maint")]
    ];

    private static IReadOnlyList<IReadOnlyList<BotButton>> CancelKeyboard() =>
        [[CancelButton]];

    private static IReadOnlyList<IReadOnlyList<BotButton>> BackHomeKeyboard() =>
        [[HomeButton]];

    private async Task<BotReply> GetSummaryReplyAsync(CancellationToken ct)
    {
        var response = await _apiClient.GetSummaryAsync(ct: ct);
        if (!response.IsSuccess)
        {
            return FormatErrorReply("Не вдалося отримати системне зведення", response);
        }

        var summary = response.Deserialize<SummaryView>();
        if (summary is null)
        {
            return new BotReply(response.PrettyBody, BackHomeKeyboard());
        }

        var sb = new StringBuilder();
        sb.AppendLine("📊 Системне зведення (System Summary)");
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"Усього лічильників: {summary.TotalMeters}"));
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"Активні: {summary.ActiveMeters} | Повірка: {summary.SuspendedMeters} | Виведені: {summary.DecommissionedMeters}"));
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"Усього показників у БД: {summary.TotalReadings}"));
        sb.AppendLine();

        foreach (var meter in summary.Meters.Take(10))
        {
            var latest = meter.LatestValue.HasValue
                ? string.Create(CultureInfo.InvariantCulture, $"{meter.LatestValue.Value}")
                : "немає";
            sb.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"• {meter.SerialNumber} ({meter.Type}, {meter.Status}) — показників: {meter.ReadingsCount}, останній: {latest}, споживання: {meter.TotalConsumption}"));
        }

        return new BotReply(sb.ToString().TrimEnd(), MainMenuKeyboard());
    }

    private async Task<BotReply> GetMetersReplyAsync(CancellationToken ct)
    {
        var response = await _apiClient.GetAllMetersAsync(ct);
        if (!response.IsSuccess)
        {
            return FormatErrorReply("Помилка отримання переліку лічильників", response);
        }

        var meters = response.Deserialize<List<MeterView>>() ?? [];
        if (meters.Count == 0)
        {
            return new BotReply("У базі поки немає зареєстрованих лічильників.", MainMenuKeyboard());
        }

        return new BotReply(FormatMetersList("📋 Перелік лічильників у системі", meters), MainMenuKeyboard());
    }

    private async Task<BotReply> SearchMetersReplyAsync(string query, CancellationToken ct)
    {
        var response = await _apiClient.SearchMetersAsync(search: query, ct: ct);
        if (!response.IsSuccess)
        {
            return FormatErrorReply("Помилка пошуку", response);
        }

        var meters = response.Deserialize<List<MeterView>>() ?? [];
        if (meters.Count == 0)
        {
            return new BotReply($"За запитом \"{query}\" лічильників не знайдено.", MainMenuKeyboard());
        }

        return new BotReply(FormatMetersList($"🔍 Результати пошуку \"{query}\"", meters), MainMenuKeyboard());
    }

    private async Task<BotReply> BuildMeterPickerReplyAsync(string mode, CancellationToken ct)
    {
        var response = await _apiClient.GetAllMetersAsync(ct);
        if (!response.IsSuccess)
        {
            return FormatErrorReply("Не вдалося завантажити список лічильників", response);
        }

        var meters = response.Deserialize<List<MeterView>>() ?? [];
        if (meters.Count == 0)
        {
            return new BotReply("Список лічильників порожній. Спочатку зареєструйте лічильник.", MainMenuKeyboard());
        }

        var title = mode switch
        {
            "reading" => "🔢 Оберіть лічильник для внесення показника:",
            "history" => "📜 Оберіть лічильник для перегляду історії показників:",
            "consumption" => "⚡ Оберіть лічильник для розрахунку споживання:",
            "maint" => "🔧 Оберіть лічильник для керування станом і повіркою:",
            _ => "Оберіть лічильник:"
        };

        var rows = meters
            .Take(12)
            .Select(m => (IReadOnlyList<BotButton>)
            [
                new BotButton($"{m.SerialNumber} · {m.Type} [{m.Status}]", $"pick:{mode}:{m.Id}")
            ])
            .ToList();
        rows.Add([HomeButton]);

        return new BotReply(title, rows);
    }

    private async Task<BotReply> HandleMeterPickedAsync(BotConversationState state, string payload, CancellationToken ct)
    {
        var parts = payload.Split(':', 2);
        if (parts.Length != 2 || !Guid.TryParse(parts[1], out var meterId))
        {
            return new BotReply("Некоректний ідентифікатор лічильника.", MainMenuKeyboard());
        }

        var mode = parts[0];
        state.SelectedMeterId = meterId;

        switch (mode)
        {
            case "reading":
                state.Step = BotFlowStep.SubmitReadingValue;
                return new BotReply(
                    "Введіть нове значення показника (число, наприклад 1450.5):",
                    CancelKeyboard());

            case "history":
                return await GetHistoryReplyAsync(meterId, ct);

            case "consumption":
                return await GetConsumptionReplyAsync(meterId, ct);

            case "maint":
                state.Step = BotFlowStep.None;
                return new BotReply(
                    $"Оберіть операцію обслуговування для лічильника {meterId}:",
                    [
                        [new("⏸ Вивести на повірку", $"act:suspend:{meterId}"), new("▶ Відновити роботу", $"act:restore:{meterId}")],
                        [new("📒 Журнал повірок", $"act:logs:{meterId}"), new("🗑 Вивести з експлуатації", $"act:decom:{meterId}")],
                        [HomeButton]
                    ]);

            default:
                return BuildMainMenu();
        }
    }

    private async Task<BotReply> HandleMaintenanceActionAsync(BotConversationState state, string payload, CancellationToken ct)
    {
        var parts = payload.Split(':', 2);
        if (parts.Length != 2 || !Guid.TryParse(parts[1], out var meterId))
        {
            return new BotReply("Некоректний запит обслуговування.", MainMenuKeyboard());
        }

        state.SelectedMeterId = meterId;

        switch (parts[0])
        {
            case "suspend":
                state.Step = BotFlowStep.SuspendAct;
                return new BotReply("⏸ Виведення на повірку (1/3)\nВведіть номер акта (наприклад, ACT-2026-01):", CancelKeyboard());

            case "restore":
                state.Step = BotFlowStep.RestoreAct;
                return new BotReply("▶ Відновлення після повірки (1/2)\nВведіть номер акта відновлення:", CancelKeyboard());

            case "logs":
                var logsResponse = await _apiClient.GetMaintenanceLogsAsync(meterId, ct);
                if (!logsResponse.IsSuccess)
                {
                    return FormatErrorReply("Не вдалося завантажити журнал обслуговування", logsResponse);
                }

                var logs = logsResponse.Deserialize<List<MaintenanceView>>() ?? [];
                if (logs.Count == 0)
                {
                    return new BotReply("Журнал обслуговування для цього лічильника порожній.", MainMenuKeyboard());
                }

                var sb = new StringBuilder();
                sb.AppendLine("📒 Журнал обслуговування:");
                foreach (var log in logs)
                {
                    sb.AppendLine(string.Create(
                        CultureInfo.InvariantCulture,
                        $"• {log.PerformedAt:yyyy-MM-dd HH:mm} | {log.Action} | Акт {log.ActNumber}: {log.Reason}"));
                }

                return new BotReply(sb.ToString().TrimEnd(), MainMenuKeyboard());

            case "decom":
                var decomResponse = await _apiClient.DecommissionMeterAsync(meterId, ct: ct);
                return decomResponse.IsSuccess
                    ? new BotReply("✅ Лічильник виведено з експлуатації.", MainMenuKeyboard())
                    : FormatErrorReply("Не вдалося вивести лічильник", decomResponse);

            default:
                return BuildMainMenu();
        }
    }

    private async Task<BotReply> GetHistoryReplyAsync(Guid meterId, CancellationToken ct)
    {
        var response = await _apiClient.GetReadingsAsync(meterId, ct);
        if (!response.IsSuccess)
        {
            return FormatErrorReply("Не вдалося отримати історію показників", response);
        }

        var readings = response.Deserialize<List<ReadingView>>() ?? [];
        if (readings.Count == 0)
        {
            return new BotReply("Для цього лічильника ще немає зафіксованих показників.", MainMenuKeyboard());
        }

        var sb = new StringBuilder();
        sb.AppendLine($"📜 Історія показників ({readings.Count}):");
        foreach (var item in readings)
        {
            sb.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"• {item.RecordedAt:yyyy-MM-dd HH:mm:ss} UTC — {item.Value}"));
        }

        return new BotReply(sb.ToString().TrimEnd(), MainMenuKeyboard());
    }

    private async Task<BotReply> GetConsumptionReplyAsync(Guid meterId, CancellationToken ct)
    {
        var response = await _apiClient.CalculateConsumptionAsync(
            meterId,
            "2020-01-01T00:00:00Z",
            "2099-12-31T23:59:59Z",
            ct);

        if (!response.IsSuccess)
        {
            return FormatErrorReply("Не вдалося обчислити споживання", response);
        }

        var dto = response.Deserialize<ConsumptionView>();
        if (dto is null)
        {
            return new BotReply(response.PrettyBody, MainMenuKeyboard());
        }

        var message = string.Create(
            CultureInfo.InvariantCulture,
            $"⚡ Споживання по {dto.SerialNumber}\n" +
            $"Початковий показник: {dto.StartValue}\n" +
            $"Кінцевий показник: {dto.EndValue}\n" +
            $"Коефіцієнт: {dto.Coefficient}\n" +
            $"Розраховане споживання: {dto.Consumption}");

        return new BotReply(message, MainMenuKeyboard());
    }

    private static BotReply HandleRegisterSerial(BotConversationState state, string text)
    {
        state.SerialNumber = text;
        state.Step = BotFlowStep.RegisterType;
        return new BotReply(
            $"Серійний номер: {text}\nКрок 2/4: оберіть тип ресурсу:",
            [
                [
                    new("⚡ Електроенергія", "regtype:Електроенергія"),
                    new("🔥 Газ", "regtype:Газ"),
                    new("💧 Вода", "regtype:Вода")
                ],
                [CancelButton]
            ]);
    }

    private static BotReply HandleRegisterLocation(BotConversationState state, string text)
    {
        state.Location = text;
        state.Step = BotFlowStep.RegisterCoefficient;
        return new BotReply(
            "Крок 4/4: введіть тарифний коефіцієнт (наприклад, 1 або 1.5):",
            CancelKeyboard());
    }

    private async Task<BotReply> HandleRegisterCoefficientAsync(BotConversationState state, string text, CancellationToken ct)
    {
        if (!decimal.TryParse(text.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var coefficient) || coefficient <= 0)
        {
            return new BotReply("Введіть додатне число для коефіцієнта (наприклад, 1.0):", CancelKeyboard());
        }

        var response = await _apiClient.RegisterMeterAsync(
            state.SerialNumber ?? string.Empty,
            state.MeterType ?? "Електроенергія",
            state.Location ?? string.Empty,
            coefficient,
            DateTimeOffset.UtcNow,
            "Зареєстровано через Telegram-бот",
            ct);

        state.Reset();
        if (!response.IsSuccess)
        {
            return FormatErrorReply("Помилка реєстрації лічильника", response);
        }

        var meter = response.Deserialize<MeterView>();
        return meter is null
            ? new BotReply("✅ Лічильник зареєстровано.", MainMenuKeyboard())
            : new BotReply(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"✅ Лічильник зареєстровано!\nID: {meter.Id}\nСерійний номер: {meter.SerialNumber}\nТип: {meter.Type}\nЛокація: {meter.Location}\nКоефіцієнт: {meter.Coefficient}"),
                MainMenuKeyboard());
    }

    private async Task<BotReply> HandleSubmitReadingValueAsync(BotConversationState state, string text, CancellationToken ct)
    {
        if (state.SelectedMeterId is not Guid meterId)
        {
            state.Reset();
            return BuildMainMenu();
        }

        if (!decimal.TryParse(text.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var value))
        {
            return new BotReply("Некоректне число. Введіть значення показника ще раз:", CancelKeyboard());
        }

        var response = await _apiClient.SubmitReadingAsync(meterId, DateTimeOffset.UtcNow, value, ct);
        if (!response.IsSuccess)
        {
            state.Reset();
            return FormatErrorReply("Показник відхилено сервером", response);
        }

        var reading = response.Deserialize<ReadingView>();
        state.Reset();

        return reading is null
            ? new BotReply("✅ Показник збережено.", MainMenuKeyboard())
            : new BotReply(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"✅ Показник збережено!\nID запису: {reading.Id}\nЗначення: {reading.Value}\nЧас: {reading.RecordedAt:yyyy-MM-dd HH:mm:ss} UTC"),
                MainMenuKeyboard());
    }

    private async Task<BotReply> HandleSearchStepAsync(BotConversationState state, string text, CancellationToken ct)
    {
        state.Reset();
        return await SearchMetersReplyAsync(text, ct);
    }

    private static BotReply HandleSuspendAct(BotConversationState state, string text)
    {
        state.ActNumber = text;
        state.Step = BotFlowStep.SuspendReason;
        return new BotReply("Крок 2/3: введіть причину повірки (наприклад, Планова повірка):", CancelKeyboard());
    }

    private static BotReply HandleSuspendReason(BotConversationState state, string text)
    {
        state.Reason = text;
        state.Step = BotFlowStep.SuspendDays;
        return new BotReply("Крок 3/3: введіть плановий термін у днях (1..90):", CancelKeyboard());
    }

    private async Task<BotReply> HandleSuspendDaysAsync(BotConversationState state, string text, CancellationToken ct)
    {
        if (state.SelectedMeterId is not Guid meterId)
        {
            state.Reset();
            return BuildMainMenu();
        }

        if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var days))
        {
            return new BotReply("Введіть ціле число днів (від 1 до 90):", CancelKeyboard());
        }

        var response = await _apiClient.SuspendMeterAsync(
            meterId,
            state.ActNumber ?? string.Empty,
            state.Reason ?? string.Empty,
            days,
            ct);

        state.Reset();
        if (!response.IsSuccess)
        {
            return FormatErrorReply("Не вдалося перевести на повірку", response);
        }

        var warningLine = string.IsNullOrWhiteSpace(response.Warning) ? string.Empty : $"\n⚠️ Попередження: {response.Warning}";
        return new BotReply($"⏸ Лічильник переведено у стан повірки (Suspended).{warningLine}", MainMenuKeyboard());
    }

    private static BotReply HandleRestoreAct(BotConversationState state, string text)
    {
        state.ActNumber = text;
        state.Step = BotFlowStep.RestoreReason;
        return new BotReply("Крок 2/2: введіть висновок/причину відновлення:", CancelKeyboard());
    }

    private async Task<BotReply> HandleRestoreReasonAsync(BotConversationState state, string text, CancellationToken ct)
    {
        if (state.SelectedMeterId is not Guid meterId)
        {
            state.Reset();
            return BuildMainMenu();
        }

        var response = await _apiClient.RestoreMeterAsync(meterId, state.ActNumber ?? string.Empty, text, ct);
        state.Reset();

        return response.IsSuccess
            ? new BotReply("▶ Лічильник відновлено у роботу (Active).", MainMenuKeyboard())
            : FormatErrorReply("Не вдалося відновити лічильник", response);
    }

    private static string FormatMetersList(string header, IReadOnlyList<MeterView> meters)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"{header} ({meters.Count}):");
        foreach (var m in meters)
        {
            sb.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"• {m.SerialNumber} | {m.Type} | {m.Location} | {m.Status} | коеф. {m.Coefficient}"));
        }

        return sb.ToString().TrimEnd();
    }

    private static BotReply FormatErrorReply(string title, ApiResponse response)
    {
        var apiError = response.Deserialize<ApiErrorView>();
        var details = apiError is not null
            ? $"{apiError.Code}: {apiError.Message}"
            : response.RawBody;

        return new BotReply(
            $"⚠️ {title} (HTTP {(int)response.StatusCode})\n{details}",
            MainMenuKeyboard());
    }

    private static async Task<BotReply> ExecuteSafeAsync(Func<Task<BotReply>> action)
    {
        try
        {
            return await action();
        }
        catch (HttpRequestException ex)
        {
            return new BotReply(
                $"❌ Немає зв'язку з сервером Labka API.\nПереконайтеся, що сервер запущено.\nДеталі: {ex.Message}",
                MainMenuKeyboard());
        }
    }
}
