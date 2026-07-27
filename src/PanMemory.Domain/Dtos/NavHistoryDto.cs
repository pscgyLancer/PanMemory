namespace PanMemory.Domain.Dtos;

public class NavHistoryDto
{
    public DateTime Date { get; set; }
    public decimal UnitNav { get; set; }
    public decimal? CumulativeNav { get; set; }
    public decimal? ChangePct { get; set; }
}
