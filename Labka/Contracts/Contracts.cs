namespace Labka.Contracts;

public sealed record RegisterMeterRequest(
    string SerialNumber,
    string Type,
    string Location,
    DateTimeOffset? InstalledAt = null,
    decimal? Coefficient = 1.0m,
    string? Notes = null
);

public sealed record SubmitReadingRequest(
    DateTimeOffset RecordedAt,
    decimal Value
);

public sealed record MeterDto(
    Guid Id,
    string SerialNumber,
    string Type,
    string Location,
    string Status,
    DateTimeOffset InstalledAt,
    decimal Coefficient,
    string? Notes = null
);

public sealed record MeterReadingDto(
    Guid Id,
    Guid MeterId,
    DateTimeOffset RecordedAt,
    decimal Value
);

public sealed record ConsumptionDto(
    Guid MeterId,
    string SerialNumber,
    DateTimeOffset PeriodStart,
    DateTimeOffset PeriodEnd,
    decimal StartValue,
    decimal EndValue,
    decimal Consumption,
    decimal Coefficient
);

public sealed record ApiError(
    string Code,
    string Message
);

public sealed record AcceptReadingResult(
    bool Accepted,
    string? Code,
    string? Message,
    MeterReadingDto? Reading
);

public sealed record SuspendMeterRequest(
    string ActNumber,
    string Reason,
    int PlannedDays = 14
);

public sealed record RestoreMeterRequest(
    string ActNumber,
    string Reason
);

public sealed record MaintenanceLogDto(
    Guid Id,
    Guid MeterId,
    string Action,
    string ActNumber,
    string Reason,
    int? PlannedDays,
    string? Warning,
    DateTimeOffset PerformedAt
);

public sealed record MaintenanceOperationResult(
    bool Success,
    string? ErrorCode,
    string? Message,
    string? Warning,
    MeterDto? Meter,
    MaintenanceLogDto? Log
);

public sealed record MeterSummaryItemDto(
    Guid MeterId,
    string SerialNumber,
    string Type,
    string Location,
    string Status,
    int ReadingsCount,
    decimal? LatestValue,
    DateTimeOffset? LatestRecordedAt,
    decimal TotalConsumption,
    decimal Coefficient
);

public sealed record SystemSummaryDto(
    int TotalMeters,
    int ActiveMeters,
    int SuspendedMeters,
    int DecommissionedMeters,
    int TotalReadings,
    DateTimeOffset GeneratedAtUtc,
    IReadOnlyList<MeterSummaryItemDto> Meters
);
