# Матриця простежуваності вимог (RTM v1.0.0 + Спринт S1)

| ID | Use Case / Sprint | Опис | Реалізований компонент / ендпоінт | Перевірка | Фактичний результат | Статус |
| --- | --- | --- | --- | --- | --- | --- |
| FR-01 | UC-01 | Внесення показника лічильника | `EnergyService.SubmitReading`, `SqliteEnergyStore.AddReading`, `ReadingRules`, `POST /api/meters/{id}/readings` | `SubmitReading_UC01_AcceptsValidReadingsAndStoresInOrder`; параметризований SQLite-тест | Валідний показник приймається та зберігається в історії | ПРОЙДЕНО |
| FR-02 | UC-02 | Реєстрація нового лічильника | `EnergyService.RegisterMeter`, `SqliteEnergyStore.AddMeter`, `POST /api/meters` | `RegisterMeter_ValidData_Returns201AndAvailableInList`; перевірки невалідних даних | `201 Created`; запис зберігається зі статусом `Active` | ПРОЙДЕНО |
| FR-03 | UC-03 | Виведення лічильника з експлуатації | `EnergyService.DecommissionMeter`, `POST /api/meters/{id}/decommission` | `DecommissionMeter_DecommissionsAndBlocksReadings` | `200 OK`; статус `Decommissioned`, подальші показники блокуються | ПРОЙДЕНО |
| FR-04 | UC-04 | Перегляд історії показників | `EnergyService.GetReadings`, `SqliteEnergyStore.GetReadings`, `GET /api/meters/{id}/readings` | Тести внесення та читання історії | `200 OK`; показники повертаються у хронологічному порядку | ПРОЙДЕНО |
| FR-05 | UC-05 | Розрахунок споживання за період | `EnergyService.CalculateConsumption`, `GET /api/meters/{id}/consumption` | `CalculateConsumption_ComputesAccurateValueWithCoefficient` | Споживання обчислюється з урахуванням коефіцієнта | ПРОЙДЕНО |
| US-01 | S1 | Пошук за фрагментом номера, локації чи `Notes`; фільтри типу та статусу | `EnergyService.SearchMeters`, `SqliteEnergyStore.GetAllMeters`, `GET /api/meters?search=...&type=...&status=...`, пункт 8 `Labka.Client` | `SearchMeters_US01_ФільтруєЗаФрагментомТипомТаСтатусом`; `SearchMeters_US01_НекоректнийФільтрПовертає400BadRequest` | `200 OK` зі збігами або `[]`; некоректний фільтр повертає `400 invalid_filter` | ПРОЙДЕНО |
| S1-ORM | S1 | Постійне збереження лічильників і показників у SQLite | `EnergyDbContext`, `SqliteEnergyStore`, міграція `InitialCreate` | `SqliteStore_AddReading_ПеревіряєРезультатТаІсторіюМіжКонтекстами`; повторний запуск сервера з тією самою БД | Прийняті записи залишаються доступними у спільному файлі SQLite | ПРОЙДЕНО |
| NFR-01 | UC-01—US-01 | Час обробки запитів не більше 2 с (p95) | ASP.NET Core, EF Core, SQLite | Перевірка продуктивності середовища виконання | Вимога перевіряється окремим вимірюванням під цільовим навантаженням | ПЕРЕВІРИТИ НА ЦІЛЬОВОМУ СЕРЕДОВИЩІ |
| NFR-02 | UC-01 | Перевірка часу та незменшення показників перед збереженням | `ReadingRules`, `SqliteEnergyStore.AddReading` | `SqliteStore_AddReading_ПеревіряєРезультатТаІсторіюМіжКонтекстами`; API-тести відмов | Некоректні показники відхиляються без зміни історії | ПРОЙДЕНО |
| NFR-03 | UC-01—US-01 | Розмежовані клієнтські дії | Консольний клієнт `Labka.Client`, пункти 1—8 | Ручне використання та автоматична демонстрація | Кожен сценарій доступний з окремого пункту меню | ПРОЙДЕНО |
| NFR-04 | Усі запити | Стандартизована обробка помилок | Обробка помилок API та `ApiError` | API-тести некоректних запитів і маршрутів | Помилки повертаються у форматі `ApiError` | ПРОЙДЕНО |
| NFR-06 | Усі запити | Зрозумілі повідомлення українською мовою | `ApiError`, повідомлення `Labka.Client`, Unicode JSON encoder | API-тести та ручна перевірка клієнта | Повідомлення та меню клієнта українською мовою | ПРОЙДЕНО |

## Підсумок простежуваності

Функціональні вимоги FR-01—FR-05, нефункціональні вимоги та історія US-01 пов'язані з реалізованими компонентами й перевірками. Кількість тестів і результати запуску наведено за фактичним звітом команди `dotnet test`.
