using System.ComponentModel.DataAnnotations;

namespace PanMemory.Api.Dtos;

public class HoldingDto
{
    public long Id { get; set; }
    public long AccountId { get; set; }
    public string FundCode { get; set; } = string.Empty;
    public DateTime FirstBuyDate { get; set; }
    public decimal InitialSnapshotShares { get; set; }
    public decimal InitialSnapshotCostPerShare { get; set; }
    public DateTime InitialSnapshotDate { get; set; }
    public decimal CumulativeDividend { get; set; }
    public decimal CurrentMarketValue { get; set; }
    public decimal TotalPnl { get; set; }
    public DateTime UpdatedAt { get; set; }
}

/// <summary>
/// 养基宝模式：用户只填 4 字段（账户、基金代码、持有金额、持有收益），后端反推期初快照。
/// </summary>
public class CreateHoldingDto
{
    [Required]
    public long AccountId { get; set; }

    [Required, StringLength(10)]
    public string FundCode { get; set; } = string.Empty;

    [Range(0, double.MaxValue)]
    public decimal CurrentMarketValue { get; set; }

    public decimal TotalPnl { get; set; }

    public DateTime FirstBuyDate { get; set; } = DateTime.Today;
}

/// <summary>
/// 更新：只允许更新 currentMarketValue、totalPnl（反推 shares/costPerShare）。
/// </summary>
public class UpdateHoldingDto
{
    [Range(0, double.MaxValue)]
    public decimal CurrentMarketValue { get; set; }

    public decimal TotalPnl { get; set; }
}
