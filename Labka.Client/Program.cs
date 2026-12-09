using System.Globalization;
using Labka.Client.Services;

namespace Labka.Client;

public class Program
{
    public static async Task Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var baseUrl = Environment.GetEnvironmentVariable("API_BASE_URL") ?? "http://localhost:5052/";
        if (!baseUrl.EndsWith('/')) baseUrl += "/";

        using var http = new HttpClient { BaseAddress = new Uri(baseUrl), Timeout = TimeSpan.FromSeconds(5) };
        var apiClient = new EnergyApiClient(http);

        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine("==================================================================");
        Console.WriteLine("   СИСТЕМА ОБЛІКУ ЕНЕРГОРЕСУРСІВ ОСББ — КЛІЄНТ v2.0.0");
        Console.WriteLine($"   Сервер API: {baseUrl}");
        Console.WriteLine("==================================================================");
        Console.ResetColor();

        while (true)
        {
            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("Оберіть дію:");
            Console.ResetColor();
            Console.WriteLine("1. Переглянути всі лічильники");
            Console.WriteLine("2. Зареєструвати нового лічильник (UC-02 / FR-02)");
            Console.WriteLine("3. Внести показник лічильника (UC-01 / FR-01 / NFR-02)");
            Console.WriteLine("4. Переглянути історію показників (UC-04 / FR-04)");
            Console.WriteLine("5. Обчислити споживання за період (UC-05 / FR-05)");
            Console.WriteLine("6. Вивести лічильник з експлуатації (UC-03 / FR-03)");
            Console.WriteLine("7. Запустити повну демонстрацію сценаріїв (UC-01..UC-05 + US-01 Спринт S1)");
            Console.WriteLine("8. Пошук та фільтрація лічильників (US-01 / Спринт S1)");
            Console.WriteLine("9. Тимчасово вивести лічильник на повірку (US-02 / Спринт S2)");
            Console.WriteLine("10. Відновити після повірки (US-02 / Спринт S2)");
            Console.WriteLine("11. Переглянути журнал обслуговування (US-02 / Спринт S2)");
            Console.WriteLine("12. Переглянути систему / System Summary (US-04 / FR-06)");
            Console.WriteLine("0. Вихід");
            Console.Write("\nВаш вибір: ");

            var choice = Console.ReadLine()?.Trim();
            if (choice == "0" || choice is null)
            {
                Console.WriteLine("Роботу завершено.");
                break;
            }

            try
            {
                switch (choice)
                {
                    case "1":
                        await GetAllMetersAsync(apiClient);
                        break;
                    case "2":
                        await RegisterMeterAsync(apiClient);
                        break;
                    case "3":
                        await SubmitReadingAsync(apiClient);
                        break;
                    case "4":
                        await ViewHistoryAsync(apiClient);
                        break;
                    case "5":
                        await CalculateConsumptionAsync(apiClient);
                        break;
                    case "6":
                        await DecommissionMeterAsync(apiClient);
                        break;
                    case "7":
                        await RunAutomatedDemoAsync(apiClient);
                        break;
                    case "8":
                        await SearchMetersAsync(apiClient);
                        break;
                    case "9":
                        await SuspendMeterForService(apiClient);
                        break;
                    case "10":
                        await RestoreMeterFromService(apiClient);
                        break;
                    case "11":
                        await ViewMaintenanceLogsAsync(apiClient);
                        break;
                    case "12":
                        await GetSystemSummaryAsync(apiClient);
                        break;
                    default:
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.WriteLine("Невідомий пункт меню. Спробуйте ще раз.");
                        Console.ResetColor();
                        break;
                }
            }
            catch (HttpRequestException ex)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"[ПОМИЛКА З'ЄДНАННЯ] Не вдалося зв'язатися із сервером за адресою {baseUrl}. Переконайтеся, що сервер запущено. ({ex.Message})");
                Console.ResetColor();
            }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"[ПОМИЛКА] {ex.Message}");
                Console.ResetColor();
            }
        }
    }

    private static async Task GetAllMetersAsync(EnergyApiClient apiClient)
    {
        Console.WriteLine("\n--> Отримання переліку всіх лічильників...");
        var response = await apiClient.GetAllMetersAsync();
        ShowApiResponse(response);
    }

    private static async Task SearchMetersAsync(EnergyApiClient apiClient)
    {
        Console.WriteLine("\n--- Пошук та фільтрація лічильників (US-01 / Спринт S1) ---");
        Console.Write("Фрагмент серійного номера, локації або примітки (Enter — пропустити): ");
        var search = Console.ReadLine()?.Trim();
        Console.Write("Тип ресурсу (Електроенергія / Газ / Вода, Enter — пропустити): ");
        var type = Console.ReadLine()?.Trim();
        Console.Write("Статус (Active / Suspended / Decommissioned, Enter — пропустити): ");
        var status = Console.ReadLine()?.Trim();

        var response = await apiClient.SearchMetersAsync(search, type, status);
        ShowApiResponse(response);
    }

    private static async Task RegisterMeterAsync(EnergyApiClient apiClient)
    {
        Console.WriteLine("\n--- Реєстрація нового лічильника (UC-02) ---");
        Console.Write("Серійний номер (наприклад, EL-2026-101): ");
        var serialNumber = Console.ReadLine()?.Trim() ?? "";
        Console.Write("Тип (Електроенергія / Газ / Вода): ");
        var type = Console.ReadLine()?.Trim() ?? "Електроенергія";
        Console.Write("Місце встановлення (наприклад, кв. 24): ");
        var location = Console.ReadLine()?.Trim() ?? "";
        Console.Write("Тарифний коефіцієнт (за замовчуванням 1.0): ");
        var coefInput = Console.ReadLine()?.Trim();
        var coef = decimal.TryParse(coefInput, NumberStyles.Any, CultureInfo.InvariantCulture, out var c) ? c : 1.0m;
        Console.Write("Примітка (Notes, необов'язково): ");
        var notes = Console.ReadLine()?.Trim();

        var response = await apiClient.RegisterMeterAsync(serialNumber, type, location, coef, DateTimeOffset.UtcNow, notes);
        ShowApiResponse(response);
    }

    private static async Task SubmitReadingAsync(EnergyApiClient apiClient)
    {
        Console.WriteLine("\n--- Внесення показника лічильника (UC-01) ---");
        Console.Write("ID лічильника (GUID): ");
        var meterIdInput = Console.ReadLine()?.Trim();
        if (!Guid.TryParse(meterIdInput, out var meterId))
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("Некоректний формат GUID.");
            Console.ResetColor();
            return;
        }

        Console.Write("Дата та час (ISO 8601, наприклад 2026-06-01T12:00:00Z, залиште порожнім для поточного часу): ");
        var timeInput = Console.ReadLine()?.Trim();
        DateTimeOffset recordedAt;
        if (string.IsNullOrWhiteSpace(timeInput))
        {
            recordedAt = DateTimeOffset.UtcNow;
        }
        else if (!DateTimeOffset.TryParse(timeInput, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out recordedAt))
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("Некоректний формат дати та часу (очікується ISO 8601, наприклад 2026-06-01T12:00:00Z).");
            Console.ResetColor();
            return;
        }

        Console.Write("Значення показника: ");
        var valInput = Console.ReadLine()?.Trim();
        if (!decimal.TryParse(valInput, NumberStyles.Any, CultureInfo.InvariantCulture, out var value))
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("Некоректне числове значення.");
            Console.ResetColor();
            return;
        }

        var response = await apiClient.SubmitReadingAsync(meterId, recordedAt, value);
        ShowApiResponse(response);

        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.WriteLine("Читання оновленої історії лічильника для перевірки стану...");
        Console.ResetColor();
        var historyResponse = await apiClient.GetReadingsAsync(meterId);
        ShowApiResponse(historyResponse);
    }

    private static async Task ViewHistoryAsync(EnergyApiClient apiClient)
    {
        Console.WriteLine("\n--- Перегляд історії показників (UC-04) ---");
        Console.Write("ID лічильника (GUID): ");
        var meterIdInput = Console.ReadLine()?.Trim();
        if (!Guid.TryParse(meterIdInput, out var meterId))
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("Некоректний формат GUID.");
            Console.ResetColor();
            return;
        }

        var response = await apiClient.GetReadingsAsync(meterId);
        ShowApiResponse(response);
    }

    private static async Task CalculateConsumptionAsync(EnergyApiClient apiClient)
    {
        Console.WriteLine("\n--- Обчислення споживання за період (UC-05) ---");
        Console.Write("ID лічильника (GUID): ");
        var meterIdInput = Console.ReadLine()?.Trim();
        if (!Guid.TryParse(meterIdInput, out var meterId))
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("Некоректний формат GUID.");
            Console.ResetColor();
            return;
        }

        Console.Write("Початок періоду 'from' (наприклад 2026-06-01T00:00:00Z): ");
        var from = Console.ReadLine()?.Trim() ?? "";
        Console.Write("Кінець періоду 'to' (наприклад 2026-07-01T00:00:00Z): ");
        var to = Console.ReadLine()?.Trim() ?? "";

        var response = await apiClient.CalculateConsumptionAsync(meterId, from, to);
        ShowApiResponse(response);
    }

    private static async Task DecommissionMeterAsync(EnergyApiClient apiClient)
    {
        Console.WriteLine("\n--- Виведення лічильника з експлуатації (UC-03) ---");
        Console.Write("ID лічильника (GUID): ");
        var meterIdInput = Console.ReadLine()?.Trim();
        if (!Guid.TryParse(meterIdInput, out var meterId))
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("Некоректний формат GUID.");
            Console.ResetColor();
            return;
        }

        var response = await apiClient.DecommissionMeterAsync(meterId, "Планова заміна");
        ShowApiResponse(response);
    }

    private static async Task SuspendMeterForService(EnergyApiClient apiClient)
    {
        Console.WriteLine("\n--- Тимчасово вивести лічильник на повірку (UC-02 / US-02 / Спринт S2) ---");
        Console.Write("ID лічильника (GUID): ");
        var meterIdInput = Console.ReadLine()?.Trim();
        if (!Guid.TryParse(meterIdInput, out var meterId))
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("Некоректний формат GUID.");
            Console.ResetColor();
            return;
        }

        Console.Write("Номер акта повірки (наприклад, ACT-2026-001): ");
        var actNumber = Console.ReadLine()?.Trim() ?? "";
        Console.Write("Причина повірки: ");
        var reason = Console.ReadLine()?.Trim() ?? "Планова метрологічна поверка";
        Console.Write("Плановий термін повірки (дні, наприклад 45): ");
        var daysInput = Console.ReadLine()?.Trim();
        var plannedDays = int.TryParse(daysInput, out var d) ? d : 14;

        var response = await apiClient.SuspendMeterAsync(meterId, actNumber, reason, plannedDays);
        ShowApiResponse(response);
    }

    private static async Task RestoreMeterFromService(EnergyApiClient apiClient)
    {
        Console.WriteLine("\n--- Відновити після повірки (UC-02 / US-02 / Спринт S2) ---");
        Console.Write("ID лічильника (GUID): ");
        var meterIdInput = Console.ReadLine()?.Trim();
        if (!Guid.TryParse(meterIdInput, out var meterId))
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("Некоректний формат GUID.");
            Console.ResetColor();
            return;
        }

        Console.Write("Номер акта відновлення (наприклад, ACT-2026-002): ");
        var actNumber = Console.ReadLine()?.Trim() ?? "";
        Console.Write("Причина відновлення: ");
        var reason = Console.ReadLine()?.Trim() ?? "Повірку завершено";

        var response = await apiClient.RestoreMeterAsync(meterId, actNumber, reason);
        ShowApiResponse(response);
    }

    private static async Task ViewMaintenanceLogsAsync(EnergyApiClient apiClient)
    {
        Console.WriteLine("\n--- Переглянути журнал обслуговування (US-02 / Спринт S2) ---");
        Console.Write("ID лічильника (GUID): ");
        var meterIdInput = Console.ReadLine()?.Trim();
        if (!Guid.TryParse(meterIdInput, out var meterId))
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("Некоректний формат GUID.");
            Console.ResetColor();
            return;
        }

        var response = await apiClient.GetMaintenanceLogsAsync(meterId);
        ShowApiResponse(response);
    }

    private static async Task GetSystemSummaryAsync(EnergyApiClient apiClient)
    {
        Console.WriteLine("\n--- Переглянути систему / System Summary (US-04 / FR-06) ---");
        Console.Write("Тип ресурсу (Електроенергія / Газ / Вода, Enter — пропустити): ");
        var type = Console.ReadLine()?.Trim();

        var response = await apiClient.GetSummaryAsync(type);
        ShowApiResponse(response);
    }

    public static Task RunAutomatedDemoAsync(HttpClient http)
        => RunAutomatedDemoAsync(new EnergyApiClient(http));

    private static async Task RunAutomatedDemoAsync(EnergyApiClient apiClient)
    {
        Console.ForegroundColor = ConsoleColor.Magenta;
        Console.WriteLine("\n==================================================================");
        Console.WriteLine("   ПОЧАТОК АВТОМАТИЗОВАНОЇ ДЕМОНСТРАЦІЇ (UC-01–UC-05, US-01, US-02)");
        Console.WriteLine("==================================================================");
        Console.ResetColor();

        var serial = $"DEMO-{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";

        Console.WriteLine("\n[КРОК 1] Реєстрація нового лічильника в SQLite (UC-02, FR-02, Спринт S1)");
        var regRes = await apiClient.RegisterMeterAsync(serial, "Електроенергія", "вул. Грушевського, 4, кв. 10", 1.5m, DateTimeOffset.Parse("2026-01-01T00:00:00Z", CultureInfo.InvariantCulture), "Двозонний лічильник день/ніч (Спринт S1)");
        ShowApiResponse(regRes);
        if (!regRes.IsSuccess)
            return;
        var meterId = regRes.Deserialize<RegisteredMeter>()!.Id;

        Console.WriteLine("\n[КРОК 2] Внесення першого базового показника 1200 (UC-01, FR-01, AC-01)");
        var res1 = await apiClient.SubmitReadingAsync(meterId, DateTimeOffset.Parse("2026-06-01T00:00:00Z", CultureInfo.InvariantCulture), 1200.0m);
        ShowApiResponse(res1);

        Console.WriteLine("\n[КРОК 3] Внесення другого показника 1260 на 01.07.2026 (UC-01, AC-01)");
        var res2 = await apiClient.SubmitReadingAsync(meterId, DateTimeOffset.Parse("2026-07-01T00:00:00Z", CultureInfo.InvariantCulture), 1260.0m);
        ShowApiResponse(res2);

        Console.WriteLine("\n[КРОК 4] Спроба внести показник із повторною/ранішою датою 01.06.2026 (AC-02, NFR-02)");
        var resInvDate = await apiClient.SubmitReadingAsync(meterId, DateTimeOffset.Parse("2026-06-01T00:00:00Z", CultureInfo.InvariantCulture), 1300.0m);
        ShowApiResponse(resInvDate);

        Console.WriteLine("\n[КРОК 5] Спроба внести менший показник 1199 на 01.08.2026 (AC-03, NFR-02)");
        var resLower = await apiClient.SubmitReadingAsync(meterId, DateTimeOffset.Parse("2026-08-01T00:00:00Z", CultureInfo.InvariantCulture), 1199.0m);
        ShowApiResponse(resLower);

        Console.WriteLine("\n[КРОК 6] Перевірка історії (UC-04, FR-04): стан даних залишився незмінним (2 записи)");
        var histRes = await apiClient.GetReadingsAsync(meterId);
        ShowApiResponse(histRes);

        Console.WriteLine("\n[КРОК 7] Розрахунок споживання за період 01.06 - 01.07 (UC-05, FR-05, AC-04)");
        var calcRes = await apiClient.CalculateConsumptionAsync(meterId, "2026-06-01T00:00:00Z", "2026-07-01T00:00:00Z");
        ShowApiResponse(calcRes);

        Console.WriteLine($"\n[КРОК 8] Спринт S1 (US-01): Пошук лічильника за серійним номером '{serial}' та статусом Active");
        var searchRes = await apiClient.SearchMetersAsync(serial, null, "Active");
        ShowApiResponse(searchRes);

        Console.WriteLine("\n[КРОк 9] Спринт S1 (US-01 відмова): Передача невалідного статусу фільтрації status=UnknownStatus");
        var badFilterRes = await apiClient.SearchMetersAsync(null, null, "UnknownStatus");
        ShowApiResponse(badFilterRes);

        Console.WriteLine("\n[КРОК 10] Виведення лічильника з експлуатації (UC-03, FR-03)");
        var decRes = await apiClient.DecommissionMeterAsync(meterId, "Тестове виведення");
        ShowApiResponse(decRes);

        Console.WriteLine("\n[КРОК 11] Демонстрація S2: спроба внести показник у виведений лічильник (UC-03 відмова)");
        var resDec = await apiClient.SubmitReadingAsync(meterId, DateTimeOffset.Parse("2026-08-01T00:00:00Z", CultureInfo.InvariantCulture), 1300.0m);
        ShowApiResponse(resDec);

        // US-02 S2 Demo
        Console.WriteLine("\n[КРОК 12] Спринт S2: Запуск демонстрації Maintenance (US-02)");
        var s2Serial = $"{serial}-S2";
        Console.WriteLine($"\n[КРОК 12a] Спринт S2: Реєстрація лічильника {s2Serial} для сервісу повірки");
        var regS2Res = await apiClient.RegisterMeterAsync(s2Serial, "Електроенергія", "вул. Грушевського, 4, кв. 10", 1.5m, DateTimeOffset.Parse("2026-01-01T00:00:00Z", CultureInfo.InvariantCulture), "Лічильник для демонстрації US-02");
        ShowApiResponse(regS2Res);
        if (!regS2Res.IsSuccess)
            return;
        var s2MeterId = regS2Res.Deserialize<RegisteredMeter>()!.Id;

        Console.WriteLine("\n[КРОК 12b] Спринт S2: Спроба призупинення з невалідним терміном 400 (invalid_planned_days)");
        var invalidSusRes = await apiClient.SuspendMeterAsync(s2MeterId, "ACT-2026-S2-BAD", "Планова поверка", 400);
        ShowApiResponse(invalidSusRes);

        Console.WriteLine($"\n[КРОК 12c] Спринт S2: Призупинення лічильника {s2MeterId} на 45 днів з попередженням");
        var susRes = await apiClient.SuspendMeterAsync(s2MeterId, "ACT-2026-S2", "Планова поверка", 45);
        ShowApiResponse(susRes);

        Console.WriteLine("\n[КРОК 12d] Спринт S2: Спроба внести показник у призупинений лічильник (409 Conflict meter_suspended)");
        var blockRes = await apiClient.SubmitReadingAsync(s2MeterId, DateTimeOffset.Parse("2026-08-02T00:00:00Z", CultureInfo.InvariantCulture), 1300.0m);
        ShowApiResponse(blockRes);

        Console.WriteLine("\n[КРОК 12e] Спринт S2: Відновлення після повірки (Restore)");
        var resRes = await apiClient.RestoreMeterAsync(s2MeterId, "ACT-2026-S2-2", "Повірку завершено");
        ShowApiResponse(resRes);

        Console.WriteLine("\n[КРОК 12f] Спринт S2: Перегляд журналу обслуговування MaintenanceLogs");
        var logsRes = await apiClient.GetMaintenanceLogsAsync(s2MeterId);
        ShowApiResponse(logsRes);

        Console.WriteLine("\n[КРОК 12g] Спринт S2: Повне списання (Decommission)");
        var decRes2 = await apiClient.DecommissionMeterAsync(s2MeterId, "Тестове виведення");
        ShowApiResponse(decRes2);

        Console.WriteLine($"\n[КРОК 13] Повна демонстрація завершена!");
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine("\n==================================================================");
        Console.WriteLine("   ДЕМОНСТРАЦІЮ УСПІШНО ЗАВЕРШЕНО! ДАНІ ЗБЕРЕЖЕНО В БАЗІ SQLITE.");
        Console.WriteLine("==================================================================");
        Console.ResetColor();
    }

    private sealed record RegisteredMeter(Guid Id);

    private static void ShowApiResponse(ApiResponse response)
    {
        var statusCode = (int)response.StatusCode;

        if (response.IsSuccess)
        {
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"[HTTP {statusCode} {response.StatusCode}]");
        }
        else
        {
            Console.ForegroundColor = statusCode >= 400 && statusCode < 500 ? ConsoleColor.DarkYellow : ConsoleColor.Red;
            Console.WriteLine($"[HTTP {statusCode} {response.StatusCode}]");
        }
        Console.ResetColor();

        if (!string.IsNullOrWhiteSpace(response.Warning))
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine($"[ПОПЕРЕДЖЕННЯ] {response.Warning}");
            Console.ResetColor();
        }

        Console.WriteLine(response.PrettyBody);
    }
}
