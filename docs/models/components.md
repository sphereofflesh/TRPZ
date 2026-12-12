# Діаграма компонентів досліджуваної операції (ЛР № 9)

Діаграма показує програмні компоненти, їхні надані/потрібні інтерфейси та залежності для операцій обліку показників, зокрема досліджуваної в JMeter операції читання історії `GET /api/meters/{id}/readings`.

## Межа вимірювання швидкодії (JMeter)

Під час нефункціональної перевірки `Apache JMeter` звертається безпосередньо до HTTP REST API компонента `Labka.WebApi`, тому вимірювання охоплює ланцюжок:
`HTTP Request (JMeter) -> Labka.WebApi -> EnergyService -> IEnergyStore (SqliteEnergyStore) -> EnergyDbContext -> SQLite`.

```mermaid
flowchart LR
    subgraph ClientSide["Клієнтська підсистема (Labka.Client)"]
        ConsoleUI["«component»\nProgram (Console UI)"]
        ApiFacade["«component»\nEnergyApiClient (Facade)"]
        ConsoleUI -- "потрібний інтерфейс\n(виклики фасаду)" --> ApiFacade
    end

    JMeter["«tool»\nApache JMeter\n(HTTP Load / Latency)"]

    subgraph ServerSide["Серверна підсистема (Labka)"]
        WebApi["«component»\nLabka.WebApi (Program.cs)\nнадає REST API /api/meters/*"]
        EnergySvc["«component»\nEnergyService"]
        MaintSvc["«component»\nMaintenanceService"]
        StoreIface(("IEnergyStore\n(наданий інтерфейс)"))
        SqliteStore["«component»\nSqliteEnergyStore"]
        InMemStore["«component»\nInMemoryEnergyStore"]
        DbCtx["«component»\nEnergyDbContext (EF Core)"]

        WebApi -. "викликає" .-> EnergySvc
        WebApi -. "викликає" .-> MaintSvc
        EnergySvc -. "залежить від (потрібний)" .-> StoreIface
        SqliteStore -- "реалізує" --> StoreIface
        InMemStore -- "реалізує" --> StoreIface
        SqliteStore -. "використовує" .-> DbCtx
        MaintSvc -. "використовує" .-> DbCtx
    end

    DbFile[("SQLite Database\n(Meters, MeterReadings,\nMaintenanceLogs)")]

    ApiFacade -. "HTTP/JSON\nREST API" .-> WebApi
    JMeter -. "GET /api/meters/{id}/readings\n(межа вимірювання p95)" .-> WebApi
    DbCtx -. "SQL / EF Core" .-> DbFile
```

## Відповідність фактичному коду (`v2.1.0-rc.2`)

- **Клієнт:** `Labka.Client/Program.cs` використовує фасад `Labka.Client/Services/EnergyApiClient.cs` (без прямих викликів `HttpClient` у меню).
- **REST API:** `Labka/Program.cs` (`MapGet("/api/meters/{id:guid}/readings", ...)` викликає `EnergyService.GetReadings`).
- **Служба та сховище:** `EnergyService` залежить від інтерфейсу `IEnergyStore`; у робочій конфігурації використовується `SqliteEnergyStore`, що читає `MeterReadings` через `EnergyDbContext.Readings.AsNoTracking()` із сортуванням за `RecordedAt`.
