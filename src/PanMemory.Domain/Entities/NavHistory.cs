namespace PanMemory.Domain.Entities;

public class NavHistory
{
    public string FundCode { get; set; } = string.Empty;
    public Fund? Fund { get; set; }
    public DateTime Date { get; set; }
    public decimal UnitNav { get; set; }
    public decimal? CumulativeNav { get; set; }
    public decimal? ChangePct { get; set; }
}
