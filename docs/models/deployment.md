# Діаграма розгортання EnergyAccounting v2.1.0

Схема показує ізольований каталог релізу, окреме постійне сховище SQLite, клієнтські канали та сумісний сценарій відкату. Каталоги розгортання й даних мають бути окремими, щоб заміна бінарних файлів не видаляла виробничу базу.

```mermaid
flowchart TB
    subgraph Devices["<<device>> Пристрої"]
        Browser["Браузер Chrome"]
        Operator["Робоче місце оператора"]
        TelegramCloud["Зовнішня платформа Telegram"]
    end

    subgraph Environments["<<executionEnvironment>> Середовища виконання .NET 8"]
        ApiHost["ASP.NET Core Web API\nHTTP :5052"]
        ClientHost["Консольний клієнт"]
        BotHost["ASP.NET Core Telegram UI і бот\nHTTP :5088"]
        PreviousHost["Сумісна версія v2.0.0\nкоміт c895387"]
    end

    subgraph Release["<<artifact>> Ізольований каталог розгортання v2.1.0"]
        ApiDll["api/Labka.dll"]
        ClientDll["client/Labka.Client.dll"]
        BotDll["telegram-bot/Labka.TelegramBot.dll"]
        BotUi["telegram-bot/wwwroot/index.html"]
        Instructions["INSTRUCTIONS.txt"]
        PreviousDll["Окремий комплект бінарних файлів v2.0.0"]
    end

    subgraph Data["<<database>> Окремий каталог даних SQLite"]
        MainDb[("trpz-prod.db")]
        Wal["trpz-prod.db-wal\nWAL-журнал під час роботи"]
        Backup[("trpz-prod.backup.v2.1.0.db")]
    end

    Browser -->|"HTTP GET / :5088"| BotHost
    BotHost -->|"віддає статичний файл"| BotUi
    Operator --> ClientHost
    ClientHost --> ClientDll
    ClientDll -->|"HTTP/JSON, API_BASE_URL=http://localhost:5052/"| ApiHost
    BotHost --> BotDll
    BotDll -->|"HTTP/JSON, API_BASE_URL=http://localhost:5052/"| ApiHost
    BotDll -->|"TELEGRAM_BOT_TOKEN задано: HTTPS long-polling"| TelegramCloud

    ApiHost --> ApiDll
    ApiHost -->|"ConnectionStrings__Energy"| MainDb
    MainDb <--> Wal
    Instructions -.->|"описує запуск і конфігурацію"| ApiDll
    Instructions -.->|"описує запуск"| ClientDll
    Instructions -.->|"описує запуск"| BotDll
    MainDb -.->|"після PRAGMA wal_checkpoint(TRUNCATE)"| Backup

    PreviousDll -.->|"після зупинки v2.1.0 і резервного копіювання"| PreviousHost
    PreviousHost -->|"ConnectionStrings__Energy\nтой самий сумісний файл БД"| MainDb
```

## Ізоляція та відкат

- Архів розгортається в окремий каталог версії, наприклад `/opt/energy-v2.1.0` або `C:\deploy\energy-v2.1.0`. API, консольний клієнт і Telegram-бот запускаються з відповідних підкаталогів `api/`, `client/`, `telegram-bot/`.
- Каталог даних зберігається окремо від каталогу релізу. Для сервера `ConnectionStrings__Energy` вказує на `trpz-prod.db`; SQLite може створювати поруч WAL-файл під час роботи.
- За відсутності `TELEGRAM_BOT_TOKEN` локальний вебінтерфейс доступний у Chrome за адресою `http://localhost:5088`. За наявності токена Telegram-бот додатково виконує HTTPS long-polling до Telegram Bot API. Токен задається середовищем і не зберігається в пакеті.
- Перед резервним копіюванням зупиніть сервер, виконайте `PRAGMA wal_checkpoint(TRUNCATE)` і скопіюйте узгоджений файл бази до `trpz-prod.backup.v2.1.0.db`. Не видаляйте WAL-файли активної бази вручну.
- Відкат виконується перемиканням на сумісні бінарні файли v2.0.0 з коміту `c895387`, а не відновленням старої копії поверх актуальної бази. У версіях v2.0.0 і v2.1.0 однакові міграції `InitialCreate` та `AddMaintenanceLogs`; перед зміною версії зупиніть сервіси й збережіть резервну копію.
