# Результати статичного аналізу коду (ЛР № 9)

Нижче зафіксовано фактичні результати перевірки проєкту вбудованим аналізатором .NET (`EnableNETAnalyzers=true`, `AnalysisLevel=latest-recommended`) до та після стабілізації, а також шаблон запису запуску **SonarQube Community Build / SonarScanner for .NET** (п. 9.3.8, лістинг 9.7).

---

## 1. Статичний аналіз .NET SDK (`AnalysisLevel=latest-recommended`)

- **Початковий коміт:** `b30d20e` (`Merge pull request #15`)
- **Команда перевірки:**
  ```bash
  dotnet build Labka/Labka.csproj --no-restore --no-incremental /p:EnableNETAnalyzers=true /p:AnalysisLevel=latest-recommended
  dotnet build Labka.Client/Labka.Client.csproj --no-restore --no-incremental /p:EnableNETAnalyzers=true /p:AnalysisLevel=latest-recommended
  ```
- **Початкові фактичні зауваження в робочих проєктах:**
  1. **`CA1826` (`Labka/Services/EnergyService.cs`, рядки 175–176):** використання LINQ-методів `FirstOrDefault()` та `LastOrDefault()` замість прямого індексування колекції `IReadOnlyList<MeterReading>` у методі `GetSummary`.
  2. **`CA1852` (`Labka/Program.cs`, рядок 323):** негерметизований внутрішній тип `record WeatherForecast`.
  3. **`CA1305` (`Labka.Client/Program.cs`, 8 спрацювань у `RunAutomatedDemoAsync`):** виклики `DateTimeOffset.Parse(string)` без явного `IFormatProvider` (залежність від поточної локалі системи).
  4. **Інформаційні / сторонні зауваження (залишено без змін з обґрунтуванням):**
     - `CA1716` (`Labka/Services/IEnergyStore.cs`, параметр `to`) — інтерфейсний параметр в API; перейменування порушить іменовані аргументи в тестах/існуючих викликах.
     - `CA1861` (`Labka/Migrations/20261127000000_InitialCreate.cs`) — автоматично згенерований код міграції EF Core; не редагується вручну.
- **Виконане виправлення (`Labka` + `Labka.Client`):**
  - У `EnergyService.GetSummary` використано `readings[0]` та `readings[^1]` з перевіркою `readings.Count > 0`.
  - У `Labka/Program.cs` додано модифікатори `internal sealed` до `WeatherForecast`.
  - У `Labka.Client/Program.cs` передано `CultureInfo.InvariantCulture` до всіх `DateTimeOffset.Parse(...)`, а в `SubmitReadingAsync` замінено небезпечний `Parse` на `DateTimeOffset.TryParse`.
- **Повторний результат після змін:**
  - `Labka.Client.csproj`: **`0 Warning(s), 0 Error(s)`** (усі 8 `CA1305` усунуто).
  - `Labka.csproj`: попередження `CA1826` та `CA1852` повністю усунуто (лишилися лише 4 обґрунтовані `CA1716` / `CA1861`).
  - Автоматизовані тести після змін: **`67/67` пройдено** (`0` помилок, `0` пропусків).

---

## 2. Результат статичного аналізу SonarQube Community Build (форма п. 9.3.8 / лістинг 9.7)

> Після запуску `scripts/run-sonar.ps1` заповніть фактичні значення з вебінтерфейсу SonarQube:

- **Початковий коміт:** `b30d20e`
- **Проєкт і початковий аналіз:** `<URL проєкту в SonarQube, напр. http://localhost:9000/dashboard?id=energy-accounting>`
- **Версії сервера та сканера:** `SonarQube Community Build <версія> / dotnet-sonarscanner <версія>`
- **Профіль правил і область аналізу:** `Sonar way (C#), Overall Code (Labka.sln)`
- **Правило та повідомлення:** `<Код правила Sonar (напр. S6602 / S1135 / S4487 або "0 Issues у досліджуваній категорії")>`
- **Розташування в коді:** `<файл і рядок>`
- **Можлива проблема та її наслідок:** `<опис дослідженого повідомлення>`
- **Рішення та пов'язана задача:** `<виправлено / хибне спрацювання / обґрунтування + посилання на картку Канбан / PR>`
- **Коміт після зміни:** `<SHA коміту після виправлення>`
- **Повторний аналіз:** `<URL повторного аналізу в SonarQube>`
- **Стан повідомлення та висновок:** `<Closed / Resolved / критерій виконано>`
