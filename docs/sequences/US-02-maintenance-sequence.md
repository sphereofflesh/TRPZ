# Діаграма послідовності: US-02 Послідовність обслуговування

**Автор реалізації:** Трофименко Арсеній  
**Рецензент:** Ткаченко Богдан  
**Пов'язані вимоги:** FR-02, US-02, AC-02, AC-03, NFR-02  
**Дата:** 05.12.2026  

## Опис сценарію

Цей сценарій описує повний цикл **US-02** - тимчасове призупинення лічильника на повірку та його відновлення, з використанням atomic MaintenanceLog.

### Кроки сценарію

1. **Реєстрація нового лічильника** - створення лічильника з серійним номером, типом, локацією, коефіцієнтом та приміткою `Notes`.
2. **Призупинення лічильника** - виклик `POST /api/meters/{id}/suspend` з даними акта повірки та плановим терміном (45 днів).
3. **Валидація** - сервер перевіряє:
   - Чи лічильник не виведено з експлуатації
   - Чи лічильник не перебуває в стані `Suspended` 
   - Чи плановий термін повірки в межах 1-90 днів
4. **Додавання запису MaintenanceLog** - призупинення створює атомарний запис у таблиці `MaintenanceLogs` з даними акта.
5. **Зміна статусу** - лічильник переходить в стан `Suspended` і приємні показники блокуються.
6. **Відновлення** - виклик `POST /api/meters/{id}/restore` з даними акта відновлення.
7. **Відновлення стану** - лічильник переходить в стан `Active` і приємні показники знову дозволяються.
8. **Перегляд журналу** - запит `GET /api/meters/{id}/maintenance` для перегляду історії.

### Ключові переваги

- **Атомарність** - `SaveChangesAsync()` виконується в одному транзакційному контексті
- **Повна цілісність** - якщо виникне помилка під час відновлення, лог не збережеться
- **Повна відповідність** - всі дані (лічильник, лог, статус) залишаються в синхронізації
- **Повідомлення** - сервер повідомляє про попередження, якщо плановий термін перевищує стандартні 30 днів

### Ключові вимоги

- **AC-US02-01**: Призупинення лічильника на `Suspended` з даними акта повірки
- **AC-US02-02**: Блокування показників під час призупинення
- **AC-US02-03**: Відновлення лічильника в стан `Active` після завершення повірки
- **AC-US02-04**: Запис у `MaintenanceLogs` з даними акта, причини та плановим терміном
- **AC-US02-05**: Перевірка `MeterLifecycleRules` для влівої виліпки статусу
- **NFR-02**: Валідація параметрів акта та причини
- **NFR-03**: Розмежованість сценаріїв та клієнтських дій

## Ключові виклики API

| Ендпоінт | Метод | Параметри | Опис |
|----------|-------|-----------|------|
| `/api/meters` | POST | `RegisterMeterRequest` | Реєстрація нового лічильника |
| `/api/meters/{id}/suspend` | POST | `SuspendMeterRequest` | Призупинення лічильника |
| `/api/meters/{id}/restore` | POST | `RestoreMeterRequest` | Відновлення лічильника |
| `/api/meters/{id}/maintenance` | GET | - | Перегляд журналу обслуговування |

## Ключові виклики сервісу

1. `MaintenanceService.SuspendAsync(meterId, request, ct)`
2. `MaintenanceService.RestoreAsync(meterId, request, ct)`
3. `MaintenanceService.GetLogsAsync(meterId, ct)`

## Ключові перевірки логіки

1. **EvaluateSuspend** - перевірка стану, акта, причини та планового терміну
2. **EvaluateRestore** - перевірка, що лічильник у стані `Suspended`
3. **MeterLifecycleRules** - валідація правил зміни стану
4. **Database transaction** - атомарність `SaveChangesAsync()`
5. **Синхронізація** - `lock(DbLock)` для `InMemoryEnergyStore` та `SqliteEnergyStore`

## Діаграма послідовності (Mermaid)

```mermaid
sequenceDiagram
    participant User as Користувач
    participant Client as Labka.Client
    participant API as Web API
    participant Service as EnergyService
    participant MaintenanceService as MaintenanceService
    participant Store as SqliteEnergyStore
    participant Logs as MaintenanceLogs

    User->>Client: Запускає сценарій US-02
    User->>Client: Вибирає пункт меню 9 (US-02)
    
    Client->>API: POST /api/meters/{id}/suspend (SuspendMeterRequest)
    Client->>API: POST /api/meters/{id}/restore (RestoreMeterRequest)
    Client->>API: GET /api/meters/{id}/maintenance (US-02)

    API->>Service: SuspendMeter(id, request)
    Service->>MaintenanceService: SuspendAsync(meterId, request, ct)
    MaintenanceService->>Store: AddReading(meterId, recordedAt, value)
    Store->>MaintenanceLogs: INSERT atomic
    MaintenanceService->>Store: UpdateMeterStatus(meterId, Suspended)
    Store->>Store: SaveChanges() (atomic)
    
    Note over Store: Транзакція завершується успішно
    Store-->>Service: Success
    Service-->>API: 200 OK (MaintenanceOperationResult)
    API-->>Client: 200 OK { status: true, warning: "Увага: 45 днів > 30 днів" }
    
    User->>Client: Вибирає пункт меню 10 (US-02)
    User->>Client: Вибирає пункт меню 10 (відновлення)
    
    Client->>API: POST /api/meters/{id}/restore (RestoreMeterRequest)
    Client->>API: GET /api/meters/{id}/maintenance
    
    API->>Service: RestoreAsync(meterId, request)
    Service->>Store: AddReading(meterId, recordedAt, value)
    Store->>MaintenanceLogs: INSERT atomic
    MaintenanceService->>Store: UpdateMeterStatus(meterId, Active)
    Store->>Store: SaveChanges() (atomic)
    
    Note over Store: Транзакція завершується успішно
    Store-->>Service: Success
    Service-->>API: 200 OK (MaintenanceOperationResult)
    API-->>Client: 200 OK { status: true, meter: Active }
    API-->>Client: 200 OK { logs: [...] }
    Client-->>User: Показує журнал обслуговування з 2 дій: Suspend, Restore
```

## Підсумок US-02

US-02 реалізує ключову функціональність для **US-01** - швидкого пошуку і відбору лічильників. Тепер користувач може:
- Тимчасово призупинити лічильник на повірку з фіксацією акта
- Відновити його після завершення повірки
- Переглядати повну історію обслуговування
- Перевіряти, що показники блокуються під час призупинення
- Перевіряти, що лог обслуговування створюється атомарно

Ця функціональність доповнює сервісні можливості і доповнює інтеграційні тести.