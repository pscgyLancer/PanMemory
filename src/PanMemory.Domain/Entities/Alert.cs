using PanMemory.Domain.Enums;

namespace PanMemory.Domain.Entities;

public class Alert
{
    public long Id { get; set; }
    public long HoldingId { get; set; }
    public Holding? Holding { get; set; }
    public AlertType Type { get; set; }
    public decimal CurrentValue { get; set; }
    public decimal Threshold { get; set; }
    public decimal DeviationPct { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReadAt { get; set; }
}
