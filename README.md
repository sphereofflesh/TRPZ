# Система обліку енергоресурсів ОСББ (v2.1.0)

Навчальний програмний комплекс для обліку лічильників, фіксації показників і розрахунку споживання енергоресурсів. Спринти S1–S3 додали постійне збереження у SQLite, пошук і обслуговування лічильників та системне зведення. Випуск v2.1.0 містить клієнтський інтерфейс `Labka.TelegramBot`, який працює локально без токена або підключається до Telegram Bot API за наявності `TELEGRAM_BOT_TOKEN`.

## 1. Склад проєкту

- `Labka` — серверний застосунок ASP.NET Core Web API на .NET 8. Він надає REST API та зберігає дані через контракт `IEnergyStore`.
- `SqliteEnergyStore` — основне сховище з EF Core та SQLite; міграції розміщені в `Labka/Migrations/`.
- `InMemoryEnergyStore` — альтернативне сховище в оперативній пам'яті для відповідного режиму конфігурації.
- `Labka.Client` — консольний клієнт з україномовним меню; HTTP-взаємодію інкапсульовано у фасаді `EnergyApiClient` (`Labka.Client/Services/`).
- `Labka.TelegramBot` — легкий вебінтерфейс Telegram із кнопками; без токена працює локально на `http://localhost:5088`, а з `TELEGRAM_BOT_TOKEN` підключається до Telegram Bot API.
- `tests/Labka.Tests` — xUnit-модульні та інтеграційні тести, зокрема для SQLite, US-01, US-02, US-04 та клієнтського фасаду.
- `docs/` — вимоги, сценарії, проєктна документація, план тестування, RTM та записи спринтів `docs/sprints/s1.md`, `docs/sprints/s2.md`, `docs/sprints/s3.md`.

## 2. Можливості

1. **UC-01 / FR-01:** внесення показників із перевіркою хронології та незменшення значень.
2. **UC-02 / FR-02.** Реєстрація лічильника із серійним номером, типом, локацією, коефіцієнтом і необов'язковим полем `Notes`. Повторний номер повертає `409 Conflict` з кодом `duplicate_serial_number`. Номер і тип обмежені 64 символами, локація — 256 символами. Подробиці наведено в [діаграмі UC-02](docs/sequences/UC-02-register-sequence.md).
3. **UC-03 / FR-03:** виведення лічильника з експлуатації.
4. **UC-04 / FR-04:** перегляд історії показників.
5. **UC-05 / FR-05:** розрахунок споживання за період.
6. **US-01 / S1:** пошук за фрагментом серійного номера, локації або `Notes`, а також фільтрація за типом ресурсу і статусом.
7. **US-02 / S2:** тимчасове призупинення лічильника на повірку (`POST /api/meters/{id}/suspend`) з перевіркою терміну (1-90 днів) та попередженням при `plannedDays > 30`. Блокування внесення показників у стані `Suspended` (409 `meter_suspended`). Відновлення роботи (`POST /api/meters/{id}/restore`) після завершення повірки. Перегляд журналу обслуговування (`GET /api/meters/{id}/maintenance`).
8. **US-04 / FR-06 / S3.** Системне зведення (`GET /api/meters/summary`) показує кількість лічильників за статусами, загальну кількість показників і споживання за кожним лічильником. Пункт 12 клієнта підтримує фільтр `?type=...`.

Пошук (US-01) виконується через `GET /api/meters?search=...&type=...&status=...`. Порожні параметри можна не передавати. Некоректне значення фільтра або рядок пошуку довший за 100 символів повертає `400 Bad Request` з кодом `invalid_filter`.

US-02 (Спринт S2): призупинення лічильника створює атомарний запис у таблиці `MaintenanceLogs`. Якщо плановий термін перевищує 30 днів, сервер повертає `warning`. При спробі внесення показника у `Suspended` повертається `409 meter_suspended`.

## 3. SQLite та міграції

За замовчуванням сервер використовує SQLite. Рядок підключення можна задати через `ConnectionStrings__Energy`; рекомендовано зберігати файл бази поза каталогом репозиторію. Початкова міграція `InitialCreate` та `AddMaintenanceLogs` застосовуються під час запуску сервера.

Застосувати міграції вручну:

```bash
dotnet ef database update --project Labka
```

Приклад запуску з окремою базою:

```bash
ConnectionStrings__Energy="Data Source=./trpz-energy.db" \
  dotnet run --project Labka --urls "http://localhost:5052"
```

У Windows PowerShell задайте шлях до SQLite перед запуском сервера.

```powershell
$env:ConnectionStrings__Energy = "Data Source=$env:TEMP\trpz-energy.db"
dotnet run --project Labka --urls "http://localhost:5052"
```

## 4. Запуск і перевірка

Відновити залежності та зібрати рішення:

```bash
dotnet restore Labka.sln
dotnet build Labka.sln
```

Запустити сервер:

```bash
dotnet run --project Labka --urls "http://localhost:5052"
```

Сервер доступний за адресою `http://localhost:5052`. У другому терміналі запустити клієнт:

```bash
dotnet run --project Labka.Client
```

Якщо сервер працює на іншій адресі, задайте `API_BASE_URL`, наприклад `http://localhost:5052/`.

- Пункт **7** запускає демонстрацію реєстрації, показників, відмов, розрахунку, пошуку US-01, призупинення/відновлення US-02, перегляду журналу та виведення лічильника з експлуатації.
- Пункт **8** відкриває інтерактивний пошук за номером, локацією чи приміткою та фільтрацію за типом і статусом.
- Пункт **9** — тимчасово вивести лічильник на повірку (введення номера акта, причини, планового терміну).
- Пункт **10** — відновити після повірки (введення номера акта, причини).
- Пункт **11** — переглянути журнал обслуговування.
- Пункт **12** — переглянути системне зведення (System Summary, US-04).

Для перевірки збереження після перезапуску зареєструйте лічильник і внесіть показники, зупиніть сервер, а потім запустіть його з тим самим рядком підключення. Записи залишаються доступними в тій самій базі.

## 5. Автоматичні тести

Запустити всі тести:

```bash
dotnet test Labka.sln
```

У Windows PowerShell задайте окрему тимчасову SQLite-базу для тестів.

```powershell
$env:ConnectionStrings__Energy = "Data Source=$env:TEMP\trpz-test-$([guid]::NewGuid()).db"
dotnet test Labka.sln
```

Набір містить тести правил показників, API, SQLite між окремими контекстами, сценаріїв пошуку US-01, інтеграційні тести US-02 (`MaintenanceServiceTests`), тести US-04 (`SystemSummaryTests`), тести клієнтського фасаду (`EnergyApiClientTests`), регресійні тести `DuplicateSerialDefectTests`, стабілізаційні тести `QualityStabilizationTests` і Telegram-обробника (`TelegramBotHandlerTests`) — **70 тестів**.

У L8 додано регресійні тести для дубліката номера й меж довжини полів UC-02; GitHub Actions збирає покриття Coverlet (`coverage-report`). У L9 додано профіль якості, статичний аналіз (`.NET Analyzers` + скрипт `scripts/run-sonar.ps1`) і план перевірки швидкодії в Apache JMeter (`docs/quality/jmeter/history.jmx` + `scripts/seed-jmeter-db.*`).

## 6. Документація та автори

- [Примітки до випуску v2.1.0 і підсумок ЛР №10](docs/release/v2.1.0.md), [інструкція дистрибутива](artifacts/v2.1.0/INSTRUCTIONS.txt) та [діаграма розгортання](docs/models/deployment.md).
- Скрипти пакування: [PowerShell](scripts/publish-release.ps1) і [Bash](scripts/publish-release.sh).
- [Правила Kanban](docs/process/kanban.md), [журнал подій L8](docs/process/flow-events.csv) і [підсумок QA L8](docs/process/qa-summary.md).
- [Профіль якості (ЛР №9)](docs/quality/profile.md), [результати статичного аналізу](docs/quality/evidence/static-results.md) та [готовність v2.1.0-rc.2](docs/quality/release-readiness.md).
- `docs/models/components.md` — діаграма компонентів операції читання історії (JMeter).
- `docs/sprints/s1.md`, `docs/sprints/s2.md`, `docs/sprints/s3.md` — планування, виконання й ретроспективи спринтів S1–S3.
- `docs/traceability.md` — матриця простежуваності вимог (FR-01..FR-06, US-01..US-04, NFR).
- `docs/design.md` і `docs/models/implementation.md` — архітектурні рішення, ORM-відображення, діаграма класів `v2.0.0`.
- `docs/sequences/UC-01-reading-sequence.md`, `UC-02-register-sequence.md`, `US-02-maintenance-sequence.md` — діаграми послідовності.

- **Ткаченко Богдан** (`sphereofflesh`) — серверна архітектура, EF Core, міграції, сховища SQLite та In-Memory, серверна частина US-02 і US-04, виправлення дублікатів та попереджень статичного аналізу (`CA1826`, `CA1852`, `CA1305`), реалізація й тести фасаду `EnergyApiClient`; у ЛР №10 — `Labka.TelegramBot`, його обробник і тести, скрипти пакування та складання дистрибутива.
- **Трофименко Арсеній** — клієнтські сценарії та інтеграційні тести S1/S2, підключення фасаду в меню й демонстрації, пункт 12 (US-04), Канбан, профіль якості та JMeter/SonarQube артефакти, документація S1–L9; у ЛР №10 — UML-діаграма розгортання, документація релізу, Таблиця 10.1 і README.
