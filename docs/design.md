# Проєктна модель та фактична структура v1.0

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
    end

    Operator --> UC01
    Operator --> UC02
    Operator --> UC03
    Operator --> UC04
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
    Active --> Suspended : maintenance()
    Suspended --> Active : restore()
    Active --> Decommissioned : decommission()
    Decommissioned --> [*]
```

У цьому варіанті станів лічильник має життєвий цикл: зареєстрований → активний → призупинений/виведений з експлуатації. Така діаграма необхідна, бо наявна логіка зміни стану лічильника впливає на правила внесення показників.

---

## 4. Командна діаграма класів фактичної реалізації v1.0.0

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
        }

        class MeterReading {
            +Guid Id
            +Guid MeterId
            +DateTimeOffset RecordedAt
            +decimal Value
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

        class IEnergyStore {
            <<interface>>
            +GetAllMeters() IReadOnlyList~Meter~
            +GetMeter(Guid id) Meter
            +AddMeter(Meter meter) Meter
            +UpdateMeterStatus(Guid id, MeterStatus status) bool
            +GetReadings(Guid meterId, DateTimeOffset? from, DateTimeOffset? to) IReadOnlyList~MeterReading~
            +GetLastReading(Guid meterId) MeterReading
            +AddReading(Guid meterId, DateTimeOffset recordedAt, decimal value) AcceptReadingResult
            +CalculateConsumption(Guid meterId, DateTimeOffset from, DateTimeOffset to) ConsumptionResult
            +Reset() void
        }

        class InMemoryEnergyStore {
            -object _lock
            -List~Meter~ _meters
            -List~MeterReading~ _readings
            +GetAllMeters() IReadOnlyList~Meter~
            +GetMeter(Guid id) Meter
            +AddMeter(Meter meter) Meter
            +UpdateMeterStatus(Guid id, MeterStatus status) bool
            +GetReadings(Guid meterId, DateTimeOffset? from, DateTimeOffset? to) IReadOnlyList~MeterReading~
            +GetLastReading(Guid meterId) MeterReading
            +AddReading(Guid meterId, DateTimeOffset recordedAt, decimal value) AcceptReadingResult
            +CalculateConsumption(Guid meterId, DateTimeOffset from, DateTimeOffset to) ConsumptionResult
            +Reset() void
        }

        class EnergyService {
            -IEnergyStore _store
            +GetAllMeters() IReadOnlyList~MeterDto~
            +GetMeter(Guid id) MeterDto
            +RegisterMeter(RegisterMeterRequest request) RegistrationResult
            +DecommissionMeter(Guid id) DecommissionResult
            +SubmitReading(Guid meterId, SubmitReadingRequest request) AcceptReadingResult
            +GetReadings(Guid meterId, DateTimeOffset? from, DateTimeOffset? to) IReadOnlyList~MeterReadingDto~
            +CalculateConsumption(Guid meterId, DateTimeOffset from, DateTimeOffset to) ConsumptionResult
        }
    }

    namespace Contracts {
        class RegisterMeterRequest {
            +string SerialNumber
            +string Type
            +string Location
            +DateTimeOffset? InstalledAt
            +decimal? Coefficient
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

        class ApiError {
            +string Code
            +string Message
        }

        class AcceptReadingResult {
            +bool Accepted
            +string Code
            +string Message
            +MeterReadingDto Reading
        }
    }

    namespace Presentation {
        class Program_API {
            <<ASP.NET Core Web API>>
            +GetAllMeters() IResult
            +GetMeterById(Guid id) IResult
            +RegisterMeter(RegisterMeterRequest request) IResult
            +DecommissionMeter(Guid id) IResult
            +SubmitReading(Guid id, SubmitReadingRequest request) IResult
            +GetMeterReadings(Guid id, DateTimeOffset? from, DateTimeOffset? to) IResult
            +CalculateConsumption(Guid id, string from, string to) IResult
            +HealthCheck() IResult
        }

        class Labka_Client {
            <<Console Client>>
            +Main(string[] args) Task
            +GetAllMetersAsync(HttpClient http) Task
            +RegisterMeterAsync(HttpClient http) Task
            +SubmitReadingAsync(HttpClient http) Task
            +ViewHistoryAsync(HttpClient http) Task
            +CalculateConsumptionAsync(HttpClient http) Task
            +DecommissionMeterAsync(HttpClient http) Task
            +RunAutomatedDemoAsync(HttpClient http) Task
        }
    }

    %% Relationships
    Meter --> MeterStatus : has
    Meter "1" --> "0..*" MeterReading : relates to
    InMemoryEnergyStore ..|> IEnergyStore : implements
    InMemoryEnergyStore o-- Meter : stores in-memory
    InMemoryEnergyStore o-- MeterReading : stores in-memory
    InMemoryEnergyStore ..> ReadingRules : validates using
    EnergyService --> IEnergyStore : depends on
    EnergyService ..> ReadingRules : uses
    Program_API --> EnergyService : invokes
    Labka_Client ..> Program_API : HTTP REST JSON
    EnergyService ..> MeterDto : returns
    EnergyService ..> MeterReadingDto : returns
    EnergyService ..> ConsumptionDto : returns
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

    class EnergyDbContext {
        +DbSet~Meter~ Meters
        +DbSet~MeterReading~ Readings
        #OnModelCreating(ModelBuilder modelBuilder) void
    }

    class IEnergyStore {
        <<interface>>
        +GetAllMeters(string? search, string? type, MeterStatus? status) IReadOnlyList~Meter~
        +GetMeter(Guid id) Meter
        +AddMeter(Meter meter) Meter
        +UpdateMeterStatus(Guid id, MeterStatus status) bool
        +GetReadings(Guid meterId, DateTimeOffset? from, DateTimeOffset? to) IReadOnlyList~MeterReading~
        +AddReading(Guid meterId, DateTimeOffset recordedAt, decimal value) AcceptReadingResult
        +CalculateConsumption(Guid meterId, DateTimeOffset from, DateTimeOffset to) ConsumptionResult
    }

    class InMemoryEnergyStore {
        -object _lock
        -List~Meter~ _meters
        -List~MeterReading~ _readings
    }

    class SqliteEnergyStore {
        -EnergyDbContext _db
    }

    Meter "1" --> "0..*" MeterReading : показники (MeterId)
    InMemoryEnergyStore ..|> IEnergyStore : implements
    SqliteEnergyStore ..|> IEnergyStore : implements
    SqliteEnergyStore --> EnergyDbContext : uses (Scoped DI)
    EnergyDbContext --> Meter : maps to table Meters
    EnergyDbContext --> MeterReading : maps to table MeterReadings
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

