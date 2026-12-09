using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;
using Labka.Contracts;
using Labka.Data;
using Labka.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var connectionString = builder.Configuration.GetConnectionString("Energy")
    ?? "Data Source=/tmp/trpz-energy.db";

var useInMemory = builder.Configuration.GetValue<bool>("UseInMemoryStore");

builder.Services.AddDbContext<EnergyDbContext>(options =>
    options.UseSqlite(connectionString));

if (useInMemory)
{
    // In-Memory storage singleton (thread-safe with lock)
    builder.Services.AddSingleton<IEnergyStore, InMemoryEnergyStore>();
}
else
{
    // Relational SQLite storage via Entity Framework Core (Scoped per HTTP request)
    builder.Services.AddScoped<IEnergyStore, SqliteEnergyStore>();
}

builder.Services.AddScoped<EnergyService>();
builder.Services.AddScoped<IMaintenanceService, MaintenanceService>();

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    options.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    options.SerializerOptions.Encoder = JavaScriptEncoder.Create(UnicodeRanges.BasicLatin, UnicodeRanges.Cyrillic);
});

var app = builder.Build();

if (!useInMemory)
{
    lock (Program.MigrationLock)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EnergyDbContext>();
        db.Database.Migrate();
    }
}

// Global Exception Handler to avoid leaking internal stack traces (NFR-04)
app.Use(async (context, next) =>
{
    try
    {
        await next(context);
    }
    catch (BadHttpRequestException ex)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new ApiError("invalid_request", $"Некоректне тіло запиту: {ex.Message}"));
    }
    catch (JsonException ex)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new ApiError("invalid_json", $"Помилка парсингу JSON: {ex.Message}"));
    }
    catch (DbUpdateException)
    {
        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new ApiError("storage_unavailable", "Не вдалося підтвердити запис у реляційному сховищі."));
    }
    catch (Exception)
    {
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new ApiError("internal_error", "Виникла непередбачена внутрішня помилка сервера."));
    }
});

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

// Health check endpoint
app.MapGet("/health", () => Results.Ok(new
{
    status = "Healthy",
    storage = useInMemory ? "InMemory" : "SQLite",
    timestamp = DateTimeOffset.UtcNow
}))
.WithName("HealthCheck")
.WithOpenApi();

// Retain weatherforecast for backward compatibility with initial tests
var summaries = new[]
{
    "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
};

app.MapGet("/weatherforecast", () =>
{
    var forecast = Enumerable.Range(1, 5).Select(index =>
        new WeatherForecast
        (
            DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
            Random.Shared.Next(-20, 55),
            summaries[Random.Shared.Next(summaries.Length)]
        ))
        .ToArray();
    return forecast;
})
.WithName("GetWeatherForecast")
.WithOpenApi();

// --- Energy Accounting API Endpoints (v1.1.0 / Sprint S1) ---

// UC-02 & US-01 (Sprint S1): Get all meters or search/filter by query, type, status
app.MapGet("/api/meters", (string? search, string? type, string? status, EnergyService service) =>
{
    var (success, errorCode, message, meters) = service.SearchMeters(search, type, status);
    if (!success)
    {
        return Results.BadRequest(new ApiError(errorCode ?? "invalid_filter", message ?? "Некоректні параметри фільтрації."));
    }

    return Results.Ok(meters);
})
.WithName("GetAllMeters")
.WithOpenApi();

// US-04 (Sprint S3): System-wide meter summary report
app.MapGet("/api/meters/summary", (string? type, EnergyService service) =>
{
    var (success, errorCode, message, summary) = service.GetSummary(type);
    if (!success)
    {
        return Results.BadRequest(new ApiError(errorCode ?? "invalid_filter", message ?? "Некоректні параметри фільтрації."));
    }

    return Results.Ok(summary);
})
.WithName("GetSystemSummary")
.WithOpenApi();

// UC-02: Get meter by ID
app.MapGet("/api/meters/{id:guid}", (Guid id, EnergyService service) =>
{
    var meter = service.GetMeter(id);
    return meter is not null
        ? Results.Ok(meter)
        : Results.NotFound(new ApiError("meter_not_found", $"Лічильник із ID {id} не знайдено."));
})
.WithName("GetMeterById")
.WithOpenApi();

// UC-02: Register new meter (FR-02)
app.MapPost("/api/meters", (RegisterMeterRequest request, EnergyService service) =>
{
    var (success, errorCode, message, meter) = service.RegisterMeter(request);
    if (!success)
    {
        return errorCode == "duplicate_serial_number"
            ? Results.Conflict(new ApiError(errorCode, message ?? "Лічильник із таким серійним номером уже зареєстрований."))
            : Results.BadRequest(new ApiError(errorCode ?? "invalid_meter", message ?? "Помилка валідації лічильника."));
    }

    return Results.Created($"/api/meters/{meter!.Id}", meter);
})
.WithName("RegisterMeter")
.WithOpenApi();

// UC-03: Decommission meter (FR-03)
app.MapPost("/api/meters/{id:guid}/decommission", (Guid id, EnergyService service) =>
{
    var (success, errorCode, message) = service.DecommissionMeter(id);
    if (!success)
    {
        return errorCode == "meter_not_found"
            ? Results.NotFound(new ApiError(errorCode, message!))
            : Results.Conflict(new ApiError(errorCode ?? "decommission_failed", message!));
    }

    return Results.Ok(new { message = "Лічильник успішно виведено з експлуатації." });
})
.WithName("DecommissionMeter")
.WithOpenApi();

// UC-01: Enter meter reading (FR-01, NFR-02)
app.MapPost("/api/meters/{id:guid}/readings", (Guid id, SubmitReadingRequest request, EnergyService service) =>
{
    var result = service.SubmitReading(id, request);
    if (result.Accepted)
    {
        return Results.Created($"/api/meters/{id}/readings", result.Reading);
    }

    return result.Code switch
    {
        "meter_not_found" => Results.NotFound(new ApiError(result.Code, result.Message!)),
        "invalid_value" => Results.BadRequest(new ApiError(result.Code, result.Message!)),
        "meter_decommissioned" => Results.Conflict(new ApiError(result.Code, result.Message!)),
        "meter_suspended" => Results.Conflict(new ApiError(result.Code, result.Message!)),
        "invalid_date" => Results.Conflict(new ApiError(result.Code, result.Message!)),
        "lower_value" => Results.Conflict(new ApiError(result.Code, result.Message!)),
        _ => Results.Json(new ApiError(result.Code ?? "internal_error", result.Message ?? "Неочікувана помилка."), statusCode: 500)
    };
})
.WithName("SubmitReading")
.WithOpenApi();

// UC-04: View meter reading history (FR-04)
app.MapGet("/api/meters/{id:guid}/readings", (Guid id, DateTimeOffset? from, DateTimeOffset? to, EnergyService service) =>
{
    var meter = service.GetMeter(id);
    if (meter is null)
    {
        return Results.NotFound(new ApiError("meter_not_found", $"Лічильник із ID {id} не знайдено."));
    }

    var readings = service.GetReadings(id, from, to);
    return Results.Ok(readings);
})
.WithName("GetMeterReadings")
.WithOpenApi();

// UC-05: Calculate consumption (FR-05)
app.MapGet("/api/meters/{id:guid}/consumption", (Guid id, string? from, string? to, EnergyService service) =>
{
    if (string.IsNullOrWhiteSpace(from) || !DateTimeOffset.TryParse(from, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var fromDate))
    {
        return Results.BadRequest(new ApiError("invalid_from_date", "Потрібно вказати коректну початкову дату 'from' у форматі ISO 8601."));
    }

    if (string.IsNullOrWhiteSpace(to) || !DateTimeOffset.TryParse(to, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var toDate))
    {
        return Results.BadRequest(new ApiError("invalid_to_date", "Потрібно вказати коректну кінцеву дату 'to' у форматі ISO 8601."));
    }

    var (success, errorCode, message, result) = service.CalculateConsumption(id, fromDate, toDate);
    if (!success)
    {
        return errorCode switch
        {
            "meter_not_found" => Results.NotFound(new ApiError(errorCode, message!)),
            "invalid_period" => Results.BadRequest(new ApiError(errorCode, message!)),
            "boundary_reading_not_found" => Results.NotFound(new ApiError(errorCode, message!)),
            _ => Results.BadRequest(new ApiError(errorCode ?? "calculation_error", message!))
        };
    }

    return Results.Ok(result);
})
.WithName("CalculateConsumption")
.WithOpenApi();

// US-02 (Sprint S2): Suspend meter for verification with atomic MaintenanceLog
app.MapPost("/api/meters/{id:guid}/suspend", async (Guid id, SuspendMeterRequest request, IMaintenanceService maintenanceService, CancellationToken ct) =>
{
    var result = await maintenanceService.SuspendAsync(id, request, ct);
    if (result.Success)
    {
        return Results.Ok(result);
    }

    return result.ErrorCode switch
    {
        "meter_not_found" => Results.NotFound(new ApiError(result.ErrorCode, result.Message!)),
        "already_suspended" or "meter_decommissioned" => Results.Conflict(new ApiError(result.ErrorCode, result.Message!)),
        _ => Results.BadRequest(new ApiError(result.ErrorCode ?? "invalid_request", result.Message!))
    };
})
.WithName("SuspendMeter")
.WithOpenApi();

// US-02 (Sprint S2): Restore meter to Active after verification with atomic MaintenanceLog
app.MapPost("/api/meters/{id:guid}/restore", async (Guid id, RestoreMeterRequest request, IMaintenanceService maintenanceService, CancellationToken ct) =>
{
    var result = await maintenanceService.RestoreAsync(id, request, ct);
    if (result.Success)
    {
        return Results.Ok(result);
    }

    return result.ErrorCode switch
    {
        "meter_not_found" => Results.NotFound(new ApiError(result.ErrorCode, result.Message!)),
        "not_suspended" or "meter_decommissioned" => Results.Conflict(new ApiError(result.ErrorCode, result.Message!)),
        _ => Results.BadRequest(new ApiError(result.ErrorCode ?? "invalid_request", result.Message!))
    };
})
.WithName("RestoreMeter")
.WithOpenApi();

// US-02 (Sprint S2): Get meter maintenance log history
app.MapGet("/api/meters/{id:guid}/maintenance", async (Guid id, IMaintenanceService maintenanceService, CancellationToken ct) =>
{
    var (found, logs) = await maintenanceService.GetLogsAsync(id, ct);
    return found
        ? Results.Ok(logs)
        : Results.NotFound(new ApiError("meter_not_found", $"Лічильник із ID {id} не знайдено."));
})
.WithName("GetMaintenanceLogs")
.WithOpenApi();

app.Run();

internal sealed record WeatherForecast(DateOnly Date, int TemperatureC, string? Summary)
{
    public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
}

// Потрібно, щоб тестовий проєкт міг підняти застосунок через WebApplicationFactory.
public partial class Program
{
    public static readonly object MigrationLock = new();
}

