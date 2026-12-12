# Проєктна модель та фактична структура v2.0.0

## 1. Use Case Diagram

```mermaid
flowchart LR
    Operator["Оператор обліку"]
    Manager["Енергоменеджер ОСББ"]

    subgraph System["Система обліку енергоресурсів ОСББ"]
        UC01["UC-01 Внести показник"]
        UC02["UC-02 Зареєструвати лічильник"]
        UC03["UC-03 Вивести лічильник з експлуатації"]
        UC04["UC-04 Переглянути історію показників"]
        UC05["UC-05 Обчислити споживання"]
        UC06["US-01 Пошук і фільтрація лічильників"]
        UC07["US-02 Тимчасове призупинення на повірку"]
        UC08["US-03 Відновлення після повірки"]
        UC09["US-04 Журнал обслуговування"]
    end

    Operator --> UC01
    Operator --> UC02
    Operator --> UC03
    Operator --> UC04
    Operator --> UC06
    Operator --> UC07
    Operator --> UC08
    Operator --> UC09
    Manager --> UC04
    Manager --> UC05
```

## 2. Початкова проєктна модель (з ЛР №3)

```mermaid
classDiagram
    class Operator {
        +id: string
        +fullName: string
        +enterReading(meter: Meter, dateTime: DateTime, value: decimal): void
        +registerMeter(serialNumber: string, type: string, location: string): Meter
        +decommissionMeter(meter: Meter): void
    }

    class Manager {
        +id: string
        +fullName: string
        +viewHistory(meter: Meter): MeterReading[]
        +calculateConsumption(meter: Meter, start: DateTime, end: DateTime): decimal
    }

    class Meter {
        +id: string
        +serialNumber: string
        +type: string
        +location: string
        +status: MeterStatus
        +installedAt: DateTime
        +addReading(reading: MeterReading): void
        +decommission(): void
    }

    class MeterReading {
        +id: string
        +meterId: string
        +readingDateTime: DateTime
        +value: decimal
        +validate(): bool
        +save(): void
    }

    class ConsumptionReport {
        +periodStart: DateTime
        +periodEnd: DateTime
        +totalConsumption: decimal
        +calculate(meter: Meter): decimal
    }

    class MeterStatus {
        <<enumeration>>
        Active
        Suspended
        Decommissioned
    }

    Operator --> Meter
    Manager --> Meter
    Meter "1" --> "0..*" MeterReading
    Meter --> MeterStatus
    Meter --> ConsumptionReport
    MeterReading --> ConsumptionReport
```

## 3. State Machine Diagram

```mermaid
stateDiagram-v2
    [*] --> Registered
    Registered --> Active : activateMeter()
    Active --> Active : submitReading(value)
    Active --> Suspended : suspend()
    Suspended --> Active : restore()
    Active --> Decommissioned : decommission()
    Decommissioned --> [*]
```

У цьому варіанті станів лічильник має життєвий цикл: зареєстрований → активний → призупинений/виведений з експлуатації. Така діаграма необхідна, бо наявна логіка зміни стану лічильника впливає на правила внесення показників.

---

## 4. Командна діаграма класів фактичної реалізації v2.0.0

Нижче наведено фактичну архітектуру C# компонентів рішення `Labka`, отриману в результаті зворотного проєктування (reverse engineering). Вона відображає серверну частину (Web API), предметні моделі, сервіси пам'яті з синхронізацією `lock`, DTO/контракти та консольний клієнт (`Labka.Client`).

```mermaid
classDiagram
    direction TB

    namespace Models {
        class Meter {
            +Guid Id
            +string SerialNumber
            +string Type
            +string Location
            +MeterStatus Status
            +DateTimeOffset InstalledAt
            +decimal Coefficient
            +string? Notes
        }

        class MeterReading {
            +Guid Id
            +Guid MeterId
            +DateTimeOffset RecordedAt
            +decimal Value
        }

        class MaintenanceLog {
            +Guid Id
            +Guid MeterId
            +string Action
            +string ActNumber
            +string Reason
            +int? PlannedDays
            +string? Warning
            +DateTimeOffset PerformedAt
        }

        class MeterStatus {
            <<enumeration>>
            Active
            Suspended
            Decommissioned
        }
    }

    namespace Services {
        class ReadingRules {
            <<static>>
            +ValidValue(decimal value) bool
            +ValidCoefficient(decimal value) bool
            +IsTimeLater(DateTimeOffset newAt, DateTimeOffset previousAt) bool
            +IsValueNotLower(decimal newValue, decimal previousValue) bool
            +CanAccept(DateTimeOffset newAt, decimal newValue, DateTimeOffset prevAt, decimal prevVal) bool
        }

        class MeterLifecycleRules {
            <<static>>
            +MinPlannedDays: int
            +StandardMaxDays: int
            +AbsoluteMaxDays: int
            +EvaluateSuspend(MeterStatus, string, string, int) LifecycleRuleResult
            +EvaluateRestore(MeterStatus, string, string) LifecycleRuleResult
        }

        class LifecycleRuleResult {
            +bool Allowed
            +string? ErrorCode
            +string? ErrorMessage
            +string? Warning
        }

        class IEnergyStore {
            <<interface>>
            +GetAllMeters(string? search, string? type, MeterStatus? status) IReadOnlyList<Meter>
            +GetMeter(Guid id) Meter
            +AddMeter(Meter meter) Meter
            +UpdateMeterStatus(Guid id, MeterStatus status) bool
            +GetReadings(Guid meterId, DateTimeOffset? from, DateTimeOffset? to) IReadOnlyList<MeterReading>
            +GetLastReading(Guid meterId) MeterReading
            +AddReading(Guid meterId, DateTimeOffset recordedAt, decimal value) AcceptReadingResult
            +CalculateConsumption(Guid meterId, DateTimeOffset from, DateTimeOffset to) ConsumptionResult
            +Reset() void
        }

        class IMaintenanceService {
            <<interface>>
            +SuspendAsync(Guid meterId, SuspendMeterRequest request, CancellationToken) Task<MaintenanceOperationResult>
            +RestoreAsync(Guid meterId, RestoreMeterRequest request, CancellationToken) Task<MaintenanceOperationResult>
            +GetLogsAsync(Guid meterId, CancellationToken) Task<(bool, IReadOnlyList<MaintenanceLogDto>)>
        }

        class InMemoryEnergyStore {
            -object _lock
            -List<Meter> _meters
            -List<MeterReading> _readings
            +GetAllMeters() IReadOnlyList<Meter>
            +GetMeter(Guid id) Meter
            +AddMeter(Meter meter) Meter
            +UpdateMeterStatus(Guid id, MeterStatus status) bool
            +GetReadings(Guid meterId, DateTimeOffset? from, DateTimeOffset? to) IReadOnlyList<MeterReading>
            +GetLastReading(Guid meterId) MeterReading
            +AddReading(Guid meterId, DateTimeOffset recordedAt, decimal value) AcceptReadingResult
            +CalculateConsumption(Guid meterId, DateTimeOffset from, DateTimeOffset to) ConsumptionResult
            +Reset() void
        }

        class SqliteEnergyStore {
            -object DbLock
            -EnergyDbContext _db
            +GetAllMeters() IReadOnlyList<Meter>
            +GetMeter(Guid id) Meter
            +AddMeter(Meter meter) Meter
            +UpdateMeterStatus(Guid id, MeterStatus status) bool
            +GetReadings(Guid meterId, DateTimeOffset? from, DateTimeOffset? to) IReadOnlyList<MeterReading>
            +GetLastReading(Guid meterId) MeterReading
            +AddReading(Guid meterId, DateTimeOffset recordedAt, decimal value) AcceptReadingResult
            +CalculateConsumption(Guid meterId, DateTimeOffset from, DateTimeOffset to) ConsumptionResult
            +Reset() void
        }

        class EnergyService {
            -IEnergyStore _store
            +GetAllMeters() IReadOnlyList<MeterDto>
            +SearchMeters(string? search, string? type, string? status) (bool, string?, string?, IReadOnlyList<MeterDto>?)
            +GetSummary(string? type) (bool, string?, string?, SystemSummaryDto?)
            +GetMeter(Guid id) MeterDto?
            +RegisterMeter(RegisterMeterRequest request) (bool, string?, string?, MeterDto?)
            +DecommissionMeter(Guid id) (bool, string?, string?)
            +SubmitReading(Guid meterId, SubmitReadingRequest request) AcceptReadingResult
            +GetReadings(Guid meterId, DateTimeOffset? from, DateTimeOffset? to) IReadOnlyList<MeterReadingDto>
            +CalculateConsumption(Guid meterId, DateTimeOffset from, DateTimeOffset to) (bool, string?, string?, ConsumptionDto?)
        }

        class MaintenanceService {
            -EnergyDbContext _db
            +SuspendAsync(Guid meterId, SuspendMeterRequest request, CancellationToken) Task<MaintenanceOperationResult>
            +RestoreAsync(Guid meterId, RestoreMeterRequest request, CancellationToken) Task<MaintenanceOperationResult>
            +GetLogsAsync(Guid meterId, CancellationToken) Task<(bool, IReadOnlyList<MaintenanceLogDto>)>
        }
    }

    namespace Contracts {
        class RegisterMeterRequest {
            +string SerialNumber
            +string Type
            +string Location
            +DateTimeOffset? InstalledAt
            +decimal? Coefficient
            +string? Notes
        }

        class SubmitReadingRequest {
            +DateTimeOffset RecordedAt
            +decimal Value
        }

        class MeterDto {
            +Guid Id
            +string SerialNumber
            +string Type
            +string Location
            +string Status
            +DateTimeOffset InstalledAt
            +decimal Coefficient
            +string? Notes
        }

        class MeterReadingDto {
            +Guid Id
            +Guid MeterId
            +DateTimeOffset RecordedAt
            +decimal Value
        }

        class ConsumptionDto {
            +Guid MeterId
            +string SerialNumber
            +DateTimeOffset PeriodStart
            +DateTimeOffset PeriodEnd
            +decimal StartValue
            +decimal EndValue
            +decimal Consumption
            +decimal Coefficient
        }

        class SystemSummaryDto {
            +int TotalMeters
            +int ActiveMeters
            +int SuspendedMeters
            +int DecommissionedMeters
            +int TotalReadings
            +DateTimeOffset GeneratedAtUtc
            +IReadOnlyList~MeterSummaryItemDto~ Meters
        }

        class MeterSummaryItemDto {
            +Guid MeterId
            +string Type
            +string Status
            +int ReadingsCount
            +decimal TotalConsumption
        }

        class ApiError {
            +string Code
            +string Message
        }

        class AcceptReadingResult {
            +bool Accepted
            +string? Code
            +string? Message
            +MeterReadingDto? Reading
        }

        class SuspendMeterRequest {
            +string ActNumber
            +string Reason
            +int PlannedDays
        }

        class RestoreMeterRequest {
            +string ActNumber
            +string Reason
        }

        class MaintenanceLogDto {
            +Guid Id
            +Guid MeterId
            +string Action
            +string ActNumber
            +string Reason
            +int? PlannedDays
            +string? Warning
            +DateTimeOffset PerformedAt
        }

        class MaintenanceOperationResult {
            +bool Success
            +string? ErrorCode
            +string? Message
            +string? Warning
            +MeterDto? Meter
            +MaintenanceLogDto? Log
        }
    }

    namespace Presentation {
        class Program_API {
            <<ASP.NET Core Web API>>
            +GetAllMeters() IResult
            +GetSystemSummary(string? type) IResult
            +GetMeterById(Guid id) IResult
            +RegisterMeter(RegisterMeterRequest request) IResult
            +DecommissionMeter(Guid id) IResult
            +SubmitReading(Guid id, SubmitReadingRequest request) IResult
            +GetMeterReadings(Guid id, DateTimeOffset? from, DateTimeOffset? to) IResult
            +CalculateConsumption(Guid id, string from, string to) IResult
            +HealthCheck() IResult
            +SuspendMeter(Guid id, SuspendMeterRequest request) IResult
            +RestoreMeter(Guid id, RestoreMeterRequest request) IResult
            +GetMaintenanceLogs(Guid id) IResult
        }

        class Labka_Client {
            <<Console Client>>
            +Main(string[] args) Task
            +RunAutomatedDemoAsync(HttpClient http) Task
            -GetSystemSummaryAsync(EnergyApiClient apiClient) Task
            -ShowApiResponse(ApiResponse response) void
        }

        class EnergyApiClient {
            -HttpClient _http
            +GetAllMetersAsync() Task~ApiResponse~
            +SearchMetersAsync(search, type, status) Task~ApiResponse~
            +RegisterMeterAsync(serialNumber, type, location, coefficient, installedAt, notes) Task~ApiResponse~
            +SubmitReadingAsync(meterId, recordedAt, value) Task~ApiResponse~
            +GetReadingsAsync(meterId) Task~ApiResponse~
            +CalculateConsumptionAsync(meterId, from, to) Task~ApiResponse~
            +DecommissionMeterAsync(meterId, reason) Task~ApiResponse~
            +SuspendMeterAsync(meterId, actNumber, reason, plannedDays) Task~ApiResponse~
            +RestoreMeterAsync(meterId, actNumber, reason) Task~ApiResponse~
            +GetMaintenanceLogsAsync(meterId) Task~ApiResponse~
            +GetSummaryAsync(type) Task~ApiResponse~
        }

        class ApiResponse {
            +HttpStatusCode StatusCode
            +bool IsSuccess
            +string RawBody
            +string? Warning
            +string PrettyBody
            +Deserialize~T~() T
        }
    }

    %% Relationships
    Meter --> MeterStatus : has
    Meter "1" --> "0..*" MeterReading : показники (MeterId)
    Meter "1" --> "0..*" MaintenanceLog : журнал (MeterId)
    InMemoryEnergyStore ..|> IEnergyStore : implements
    InMemoryEnergyStore o-- Meter : stores in-memory
    InMemoryEnergyStore o-- MeterReading : stores in-memory
    InMemoryEnergyStore ..> ReadingRules : validates using
    SqliteEnergyStore ..|> IEnergyStore : implements
    SqliteEnergyStore --> EnergyDbContext : uses (Scoped DI)
    EnergyDbContext --> Meter : maps to table Meters
    EnergyDbContext --> MeterReading : maps to table MeterReadings
    EnergyDbContext --> MaintenanceLog : maps to table MaintenanceLogs
    EnergyService --> IEnergyStore : depends on
    EnergyService ..> ReadingRules : uses
    MaintenanceService ..> MeterLifecycleRules : uses
    MaintenanceService --> IMaintenanceService : implements
    Program_API --> EnergyService : invokes
    Program_API --> MaintenanceService : invokes
    Labka_Client ..> EnergyApiClient : викликає фасад
    Labka_Client ..> ApiResponse : показує результат
    EnergyApiClient ..> Program_API : HTTP REST JSON
    EnergyApiClient ..> ApiResponse : повертає
    EnergyService ..> MeterDto : returns
    EnergyService ..> MeterReadingDto : returns
    EnergyService ..> ConsumptionDto : returns
    EnergyService ..> SystemSummaryDto : повертає
    SystemSummaryDto "1" *-- "0..*" MeterSummaryItemDto : містить
    MaintenanceService ..> MaintenanceOperationResult : returns
```

---

## 5. Зіставлення проєктної моделі (ЛР №3) та фактичної реалізації (ЛР №4)

У таблиці нижче наведено порівняльний аналіз між попереднім концептуальним задумом (ЛР №3) та фактичною реалізацією першої версії програми v1.0.0.

| Елемент / Концепція | Проєктна модель (ЛР №3) | Фактична реалізація (ЛР №4) | Обґрунтування / Причина зміни |
| --- | --- | --- | --- |
| **Актори системи (Operator, Manager)** | Змодельовані як класи предметної області з методами (`enterReading`, `registerMeter`) | Реалізовані на стороні клієнта (`Labka.Client`) у вигляді консольного меню та ролей користувача, а на сервері — у вигляді REST API маршрутів | У вебзастосунках обов'язки операцій виносяться в клієнт та контролери/мінімальні API, а користувачі не є класами обробки бізнес-логіки сервера. |
| **Зберігання даних** | Припускалося збереження безпосередньо сутностями (`MeterReading.save()`) | Виділено окремий потокобезпечний сервіс `InMemoryEnergyStore` (з `lock(_lock)`), керований інтерфейсом `IEnergyStore` | Реалізація вимоги 4.3.2 щодо зберігання об'єктів у спільній колекції оперативної пам'яті сервера протягом його роботи та синхронізації доступу між потоками. |
| **Валідація правил** | Метод `MeterReading.validate()` | Виділено чистий статичний клас `ReadingRules` та перевірки всередині `EnergyService` | Відокремлення предметних правил валідації (чиста функція без побічних ефектів) покращує тестованість (27 автоматичних тестів) та спрощує зміну правил. |
| **Ідентифікатори сутностей** | Тип `string` | Тип `Guid` | Забезпечення глобальної унікальності ID для надійного зв'язування лічильників та показників без конфліктів при паралельних запитах. |
| **Формат часових міток** | Тип `DateTime` | Тип `DateTimeOffset` з приведенням до UTC | Виключення проблем із часовими поясами при обміні даними через HTTP/JSON та порівнянні послідовності показників. |
| **Контракти обміну (DTO)** | Відсутні окремі DTO (передбачався обмін сутностями) | Створено окремі рекорди `RegisterMeterRequest`, `SubmitReadingRequest`, `MeterDto`, `MeterReadingDto`, `ConsumptionDto`, `ApiError` | Дотримання контракту програмного інтерфейсу (4.3.1) та безпека даних (клієнт не змінює внутрішній стан сутностей напряму). |
| **Розрахунок споживання** | Клас `ConsumptionReport` | Метод `EnergyService.CalculateConsumption` та запит `GET /api/meters/{id}/consumption` з DTO `ConsumptionDto` | У v1.0 достатньо оперативної операції розрахунку за обраний діапазон дат без потреби створення окремої сутності звіту в пам'яті. |
| **Зв'язки навігації** | Двосторонні посилання `Meter` ↔ `MeterReading` | Односторонній зв'язок за зовнішнім ключем `MeterId` у `MeterReading` | Спрощує серіалізацію в JSON (запобігає циклічним залежностям) та оптимізує фільтрацію показників у колекції. |

---

## 6. Модель збережуваних даних та ORM-відображення (ЛР №5 / Спринт S1)

У межах першого спринту (`S1`) доступ до даних відокремлено за контрактом сховища `IEnergyStore` із двома взаємозамінними реалізаціями:
1. **`InMemoryEnergyStore`** (Singleton) — зберігання в оперативній пам'яті для швидких ізольованих перевірок.
2. **`SqliteEnergyStore`** (Scoped) — постійне збереження в реляційній базі даних **SQLite** через **Entity Framework Core** (`EnergyDbContext`).

Для реалізації нової користувацької історії **`US-01` (Пошук та відбір лічильників за атрибутами)** модель `Meter` та початкову міграцію `InitialCreate` розширено необов'язковим атрибутом `Notes` (`string?`, до 500 символів).

### 6.1. Діаграма класів збережуваних даних

![Діаграма класів збережуваних даних](images/class-diagram.svg)

```mermaid
classDiagram
    direction LR

    class Meter {
        +Guid Id
        +string SerialNumber
        +string Type
        +string Location
        +MeterStatus Status
        +DateTimeOffset InstalledAt
        +decimal Coefficient
        +string? Notes
    }

    class MeterReading {
        +Guid Id
        +Guid MeterId
        +DateTimeOffset RecordedAt
        +decimal Value
    }

    class MaintenanceLog {
        +Guid Id
        +Guid MeterId
        +string Action
        +string ActNumber
        +string Reason
        +int? PlannedDays
        +string? Warning
        +DateTimeOffset PerformedAt
    }

    class EnergyDbContext {
        +DbSet<Meter> Meters
        +DbSet<MeterReading> Readings
        +DbSet<MaintenanceLog> MaintenanceLogs
        #OnModelCreating(ModelBuilder modelBuilder) void
    }

    class IEnergyStore {
        <<interface>>
        +GetAllMeters(string? search, string? type, MeterStatus? status) IReadOnlyList<Meter>
        +GetMeter(Guid id) Meter
        +AddMeter(Meter meter) Meter
        +UpdateMeterStatus(Guid id, MeterStatus status) bool
        +GetReadings(Guid meterId, DateTimeOffset? from, DateTimeOffset? to) IReadOnlyList<MeterReading>
        +AddReading(Guid meterId, DateTimeOffset recordedAt, decimal value) AcceptReadingResult
        +CalculateConsumption(Guid meterId, DateTimeOffset from, DateTimeOffset to) ConsumptionResult
    }

    class IMaintenanceService {
        <<interface>>
        +SuspendAsync(Guid meterId, SuspendMeterRequest request, CancellationToken) Task<MaintenanceOperationResult>
        +RestoreAsync(Guid meterId, RestoreMeterRequest request, CancellationToken) Task<MaintenanceOperationResult>
        +GetLogsAsync(Guid meterId, CancellationToken) Task<(bool, IReadOnlyList<MaintenanceLogDto>)>
    }

    class InMemoryEnergyStore {
        -object _lock
        -List<Meter> _meters
        -List<MeterReading> _readings
    }

    class SqliteEnergyStore {
        -EnergyDbContext _db
    }

    class MaintenanceService {
        -EnergyDbContext _db
    }

    Meter "1" --> "0..*" MeterReading : показники (MeterId)
    Meter "1" --> "0..*" MaintenanceLog : журнал (MeterId)
    InMemoryEnergyStore ..|> IEnergyStore : implements
    SqliteEnergyStore ..|> IEnergyStore : implements
    SqliteEnergyStore --> EnergyDbContext : uses (Scoped DI)
    EnergyDbContext --> Meter : maps to table Meters
    EnergyDbContext --> MeterReading : maps to table MeterReadings
    EnergyDbContext --> MaintenanceLog : maps to table MaintenanceLogs
```

### 6.2. Відповідність класів таблицям реляційної бази даних SQLite (ORM Mapping)

| Клас / Властивість C# | Таблиця / Стовпець SQLite | Тип SQLite та обмеження | Призначення в моделі |
| :--- | :--- | :--- | :--- |
| **`Meter`** | Таблиця **`Meters`** | — | Сутність приладу обліку |
| `Meter.Id` (`Guid`) | `Id` | `TEXT NOT NULL`, **Primary Key (`PK_Meters`)** | Унікальний ідентифікатор лічильника |
| `Meter.SerialNumber` (`string`) | `SerialNumber` | `TEXT NOT NULL`, `MaxLength(64)` | Серійний номер (використовується для пошуку в `US-01`) |
| `Meter.Type` (`string`) | `Type` | `TEXT NOT NULL`, `MaxLength(64)` | Тип ресурсу (`Електроенергія`, `Газ`, `Вода` — фільтр `US-01`) |
| `Meter.Location` (`string`) | `Location` | `TEXT NOT NULL`, `MaxLength(256)` | Адреса / місце встановлення (пошук у `US-01`) |
| `Meter.Status` (`MeterStatus`) | `Status` | `TEXT NOT NULL`, `MaxLength(32)` (`HasConversion<string>()`) | Стан життєвого циклу (`Active`, `Suspended`, `Decommissioned`) |
| `Meter.InstalledAt` (`DateTimeOffset`) | `InstalledAt` | `INTEGER NOT NULL` (UTC Ticks) | Час встановлення у форматі тактів UTC |
| `Meter.Coefficient` (`decimal`) | `Coefficient` | `TEXT NOT NULL` (InvariantCulture) | Точне збереження тарифного коефіцієнта без втрати розрядів |
| `Meter.Notes` (`string?`) | `Notes` | `TEXT NULL`, `MaxLength(500)` | Додаткова примітка точки обліку (додано в Спринті S1 для `US-01`) |
| **`MeterReading`** | Таблиця **`MeterReadings`** | — | Сутність показника лічильника |
| `MeterReading.Id` (`Guid`) | `Id` | `TEXT NOT NULL`, **Primary Key (`PK_MeterReadings`)** | Унікальний ідентифікатор запису показника |
| `MeterReading.MeterId` (`Guid`) | `MeterId` | `TEXT NOT NULL`, **Foreign Key (`FK_MeterReadings_Meters_MeterId`)** | Зовнішній ключ до `Meters.Id` (кратність `1` до `0..*`, `Cascade`) |
| `MeterReading.RecordedAt` (`DateTimeOffset`) | `RecordedAt` | `INTEGER NOT NULL` (UTC Ticks), **Unique Index `(MeterId, RecordedAt)`** | Момент фіксації показника; унікальний індекс унеможливлює дублікати часу |
| `MeterReading.Value` (`decimal`) | `Value` | `TEXT NOT NULL` (InvariantCulture) | Точне числове значення показника |
| **`MaintenanceLog`** | Таблиця **`MaintenanceLogs`** | — | Сутність журналу обслуговування (додано в Спринті S2) |
| `MaintenanceLog.Id` (`Guid`) | `Id` | `TEXT NOT NULL`, **Primary Key (`PK_MaintenanceLogs`)** | Унікальний ідентифікатор запису журналу |
| `MaintenanceLog.MeterId` (`Guid`) | `MeterId` | `TEXT NOT NULL`, **Foreign Key (`FK_MaintenanceLogs_Meters_MeterId`)** | Зовнішній ключ до `Meters.Id` (кратність `1` до `0..*`, `Cascade`) |
| `MaintenanceLog.Action` (`string`) | `Action` | `TEXT NOT NULL`, `MaxLength(32)` | Тип дії: `Suspend` або `Restore` |
| `MaintenanceLog.ActNumber` (`string`) | `ActNumber` | `TEXT NOT NULL`, `MaxLength(32)` | Номер акта повірки або відновлення |
| `MaintenanceLog.Reason` (`string`) | `Reason` | `TEXT NOT NULL`, `MaxLength(250)` | Причина операції |
| `MaintenanceLog.PlannedDays` (`int?`) | `PlannedDays` | `INTEGER NULL` | Плановий термін повірки в днях (для `Suspend`) |
| `MaintenanceLog.Warning` (`string?`) | `Warning` | `TEXT NULL`, `MaxLength(300)` | Попередження при `plannedDays > 30` |
| `MaintenanceLog.PerformedAt` (`DateTimeOffset`) | `PerformedAt` | `INTEGER NOT NULL` (UTC Ticks) | Час виконання операції у форматі тактів UTC |

---

## 7. Нововведення Спринту S2: Журнал обслуговування MaintenanceLogs

У Спринті S2 додано нову сутність `MaintenanceLog` для збереження історії метрологічних повірок лічильників.

### 7.1. Архітектура MaintenanceService

- **`MaintenanceService`** — реалізує `IMaintenanceService`, використовує конструкторний DI `EnergyDbContext`.
- **Методи:**
  - `SuspendAsync(meterId, request)` — призупиняє лічильник, створює запис `MaintenanceLog` з `Action = "Suspend"`, перевіряє `MeterLifecycleRules`.
  - `RestoreAsync(meterId, request)` — відновлює лічильник, створює запис `MaintenanceLog` з `Action = "Restore"`, перевіряє `MeterLifecycleRules`.
  - `GetLogsAsync(meterId)` — повертає історію обслуговування.

### 7.2. Атомарність транзакцій

Усі зміни (статус лічильника + запис у `MaintenanceLogs`) виконуються в одній транзакції через `await _db.SaveChangesAsync(cancellationToken)`. Перевірено тестом з SQLite-тригером, що імітує помилку запису — у такому випадку статус лічильника не змінюється, а запис у логах не створюється (повний відкат).

### 7.3. Валідація MeterLifecycleRules

- `EvaluateSuspend`: перевіряє стан (Active), валідність акта (3-32 символи), причини (не порожня, до 250 символів), плановий термін (1-90 днів). Повертає `warning`, якщо `plannedDays > 30`.
- `EvaluateRestore`: перевіряє стан (Suspended), валідність акта та причини. Не дозволяє відновити `Decommissioned` або `Active` лічильник.

### 7.4. Ендпоінти API

- `POST /api/meters/{id}/suspend` — призупинення на повірку
- `POST /api/meters/{id}/restore` — відновлення після повірки
- `GET /api/meters/{id}/maintenance` — перегляд журналу обслуговування

### 7.5. Консольний клієнт (Labka.Client)

- Пункт **9**: Призупинення лічильника на повірку (введення ActNumber, Reason, PlannedDays)
- Пункт **10**: Відновлення після повірки (введення ActNumber, Reason)
- Пункт **11**: Перегляд журналу обслуговування
- Автоматизована демонстрація (пункт 7) розширена кроками 12-13 для повного сценарію US-02

---

## 8. Зіставлення проєктної моделі та реалізації S2

| Елемент | Проєктна модель (ЛР №3) | Реалізація (S2) | Причина зміни |
| --- | --- | --- | --- |
| **MaintenanceLog** | Не було | Нова сутність з `Action`, `ActNumber`, `Reason`, `PlannedDays`, `Warning`, `PerformedAt` | Потрібно для фіксації історії повірок |
| **MeterLifecycleRules** | Не було | Статичний клас для валідації зміни стану | Визначення правил переходу між станами (Active → Suspended → Active) |
| **IMaintenanceService** | Не було | Інтерфейс для атомарних операцій | Розділення відповідальності та тестованість |
| **MaintenanceService** | Не було | Реалізація через `EnergyDbContext` (Scoped DI) | Використання EF Core для транзакційної цілісності |
| **Пункт 9-11 меню** | Не було | Додані до `Labka.Client` | Інтерактивна підтримка US-02 |

---

## 9. Підсумок

Архітектура системи еволюціонує від in-memory сховища до повноцінного реляційного збереження через EF Core + SQLite, з розділенням відповідальності між `EnergyService` (базові CRUD операції з лічильниками та показниками) та `MaintenanceService` (операції зі зміною стану та журналом обслуговування). Консольний клієнт надає повний інтерактивний доступ до всіх функцій через українське меню.
