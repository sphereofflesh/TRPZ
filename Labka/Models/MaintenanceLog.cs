namespace Labka.Models;

public sealed class MaintenanceLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid MeterId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string ActNumber { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public int? PlannedDays { get; set; }
    public string? Warning { get; set; }
    public DateTimeOffset PerformedAt { get; set; } = DateTimeOffset.UtcNow;
}
