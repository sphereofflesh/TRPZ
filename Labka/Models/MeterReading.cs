namespace Labka.Models;

public sealed class MeterReading
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid MeterId { get; set; }
    public DateTimeOffset RecordedAt { get; set; }
    public decimal Value { get; set; }
}
