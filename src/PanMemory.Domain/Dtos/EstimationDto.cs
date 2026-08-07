namespace PanMemory.Domain.Dtos;

public class EstimationDto
{
    public string FundCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public DateTime LastNavDate { get; set; }
    public decimal LastNav { get; set; }
    public decimal? EstimatedNav { get; set; }
    public decimal? EstimatedChangePct { get; set; }
    /// <summary>净值日涨跌幅（NAVCHGRT），与估值涨跌分离</summary>
    public decimal? NavChangePct { get; set; }
    public DateTime? EstimatedTime { get; set; }
}
