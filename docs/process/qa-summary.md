# Підсумок QA для L8

Перевірка від 7 грудня 2026 року охоплює [зміни PR #14](https://github.com/sphereofflesh/TRPZ/pull/14) і підготовку `v2.1.0-rc.1`.

## Реєстрація лічильника (UC-02 / FR-02)

| Сценарій | Очікуваний результат | Доказ |
| --- | --- | --- |
| Валідні дані та новий серійний номер | `201 Created`, лічильник зі статусом `Active` доступний у списку. | `EnergyApiTests.RegisterMeter_ValidData_Returns201AndAvailableInList` |
| Повторна реєстрація номера | `409 Conflict`, `duplicate_serial_number`. Новий запис у SQLite відсутній. | `DuplicateSerialDefectTests`, API та ізольована SQLite-база |
| Поле перевищує допустиму довжину | `400 Bad Request` для номера або типу понад 64 символи, для локації понад 256. | `DuplicateSerialDefectTests.RegisterMeter_ExceedingFieldLengths_IsRejectedWith400` |
| Конфлікт у клієнтському фасаді | `EnergyApiClient` зберігає статус `409` і код помилки у відповіді. | `EnergyApiClientTests.RegisterMeterAsync_WhenServerReturnsDuplicateSerialConflict_Preserves409AndPayload` |

У `v2.0.0` сервіс реєстрації додавав запис після валідації полів без попереднього пошуку дубля. L8 порівнює серійні номери без урахування регістру після видалення крайніх пробілів. Послідовні запити перевірені регресійними тестами. Одночасна реєстрація одного номера залишається поза цією перевіркою.

## Тести й покриття

У Windows з окремою SQLite-базою пройшли **64 з 64 тестів**, 0 помилок і 0 пропусків. Cobertura з [CI на main](https://github.com/sphereofflesh/TRPZ/actions/runs/47711257185) має ті самі загальні лічильники, що й локальний звіт.

| Збірка | Покриття рядків | Покриття гілок |
| --- | ---: | ---: |
| Усі збірки у звіті | 62,28% (1311/2105) | 41,01% (194/473) |
| `Labka` | 73,92% | 58,03% |
| `Labka.Client` | 20,65% | 10,11% |

Для локального повторення у Windows спочатку задайте [тестовий SQLite-файл](../../README.md#5-автоматичні-тести), а потім виконайте:

```text
dotnet test Labka.sln --collect:"XPlat Code Coverage" --results-directory ./TestResults
```

GitHub Actions завантажує `coverage.cobertura.xml` як артефакт `coverage-report`. Показники описують цей запуск Coverlet. Для `v2.0.0` історичний CI не збирав порівнюваний звіт. Перевірка продуктивності NFR-01 окремо потребує цільового середовища.
