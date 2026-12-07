# Діаграма послідовності UC-02 — реєстрація нового лічильника

**Автор реалізації:** Трофименко Арсеній  
**Рецензент:** Ткаченко Богдан  
**Пов'язані вимоги:** FR-02, UC-02, AC-02, NFR-04

Пункт 2 консольного меню надсилає `POST /api/meters` через `EnergyApiClient`. Серійний номер, тип і місце встановлення обов'язкові після видалення крайніх пробілів. Максимальна довжина цих полів становить 64, 64 і 256 символів відповідно. Примітка може містити до 500 символів. Коефіцієнт має бути додатним і за замовчуванням дорівнює 1.

| Умова | Результат |
| --- | --- |
| Некоректне поле | `400 Bad Request` з відповідним кодом `invalid_serial_number`, `invalid_type`, `invalid_location`, `invalid_notes` або `invalid_coefficient` |
| Серійний номер уже є у сховищі | `409 Conflict` з кодом `duplicate_serial_number`. Порівняння ігнорує регістр і крайні пробіли. Новий запис не створюється. |
| Валідний запит з новим номером | `201 Created` з DTO лічильника у стані `Active` та заголовком `Location` |

```mermaid
sequenceDiagram
    autonumber
    actor Operator as Оператор обліку
    participant Client as Labka.Client
    participant Facade as EnergyApiClient
    participant API as ASP.NET Core API
    participant Service as EnergyService
    participant Store as IEnergyStore (SQLite за замовчуванням)

    Operator->>Client: Ввести дані лічильника
    Client->>Facade: RegisterMeterAsync(...)
    Facade->>API: POST /api/meters
    API->>Service: RegisterMeter(request)
    Service->>Service: Нормалізувати й перевірити поля та коефіцієнт
    alt Некоректні дані
        Service-->>API: Код і повідомлення про помилку поля
        API-->>Facade: 400 Bad Request (ApiError)
    else Валідні дані
        Service->>Store: GetAllMeters()
        Store-->>Service: Поточні лічильники
        alt Номер уже зареєстровано
            Service-->>API: duplicate_serial_number
            API-->>Facade: 409 Conflict (ApiError)
        else Новий номер
            Service->>Store: AddMeter(new Meter)
            Store-->>Service: Лічильник збережено
            Service-->>API: MeterDto
            API-->>Facade: 201 Created (MeterDto, Location)
        end
    end
    Facade-->>Client: ApiResponse
    Client-->>Operator: Показати статус і результат
```
