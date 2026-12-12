namespace Labka.TelegramBot;

public sealed record BotButton(string Text, string CallbackData);

public sealed record BotReply(
    string Text,
    IReadOnlyList<IReadOnlyList<BotButton>> Buttons);

public enum BotFlowStep
{
    None,
    RegisterSerial,
    RegisterType,
    RegisterLocation,
    RegisterCoefficient,
    SubmitReadingValue,
    SearchQuery,
    SuspendAct,
    SuspendReason,
    SuspendDays,
    RestoreAct,
    RestoreReason
}

public sealed class BotConversationState
{
    public BotFlowStep Step { get; set; } = BotFlowStep.None;
    public Guid? SelectedMeterId { get; set; }
    public string? SerialNumber { get; set; }
    public string? MeterType { get; set; }
    public string? Location { get; set; }
    public string? ActNumber { get; set; }
    public string? Reason { get; set; }

    public void Reset()
    {
        Step = BotFlowStep.None;
        SelectedMeterId = null;
        SerialNumber = null;
        MeterType = null;
        Location = null;
        ActNumber = null;
        Reason = null;
    }
}

public sealed record MeterView(
    Guid Id,
    string SerialNumber,
    string Type,
    string Location,
    string Status,
    DateTimeOffset InstalledAt,
    decimal Coefficient,
    string? Notes);

public sealed record ReadingView(
    Guid Id,
    Guid MeterId,
    DateTimeOffset RecordedAt,
    decimal Value);

public sealed record SummaryMeterView(
    Guid MeterId,
    string SerialNumber,
    string Type,
    string Location,
    string Status,
    int ReadingsCount,
    decimal? LatestValue,
    DateTimeOffset? LatestRecordedAt,
    decimal TotalConsumption,
    decimal Coefficient);

public sealed record SummaryView(
    int TotalMeters,
    int ActiveMeters,
    int SuspendedMeters,
    int DecommissionedMeters,
    int TotalReadings,
    DateTimeOffset GeneratedAtUtc,
    IReadOnlyList<SummaryMeterView> Meters);

public sealed record ConsumptionView(
    Guid MeterId,
    string SerialNumber,
    DateTimeOffset PeriodStart,
    DateTimeOffset PeriodEnd,
    decimal StartValue,
    decimal EndValue,
    decimal Consumption,
    decimal Coefficient);

public sealed record MaintenanceView(
    Guid Id,
    Guid MeterId,
    string Action,
    string ActNumber,
    string Reason,
    int? PlannedDays,
    string? Warning,
    DateTimeOffset PerformedAt);

public sealed record ApiErrorView(string Code, string Message);
