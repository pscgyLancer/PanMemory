namespace PanMemory.Domain.Dtos;

public class EstimationDto
{
    public string FundCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public DateTime LastNavDate { get; set; }
    public decimal LastNav { get; set; }
    public decimal? EstimatedNav { get; set; }
    public decimal? EstimatedChangePct { get; set; }
    public DateTime? EstimatedTime { get; set; }
}
