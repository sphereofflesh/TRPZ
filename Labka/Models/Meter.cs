namespace Labka.Models;

public sealed class Meter
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string SerialNumber { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public MeterStatus Status { get; set; } = MeterStatus.Active;
    public DateTimeOffset InstalledAt { get; set; } = DateTimeOffset.UtcNow;
    public decimal Coefficient { get; set; } = 1.0m;
    public string? Notes { get; set; }
}
