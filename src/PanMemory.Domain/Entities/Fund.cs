using PanMemory.Domain.Enums;

namespace PanMemory.Domain.Entities;

public class Fund
{
    public string Code { get; set; } = string.Empty;  // 6位
    public string Name { get; set; } = string.Empty;
    public FundType Type { get; set; }
    public decimal LatestNav { get; set; }
    public DateTime? LatestNavDate { get; set; }
    public decimal? LatestEstimation { get; set; }
    public DateTime? LatestEstimationTime { get; set; }
    public decimal? LatestChangePct { get; set; }
    /// <summary>最新净值日涨跌幅（真实，与估值分离）</summary>
    public decimal? LatestNavChangePct { get; set; }
    /// <summary>昨日涨幅：最新净值日之前一个净值日的涨跌幅</summary>
    public decimal? PreviousChangePct { get; set; }
}
