using System.ComponentModel.DataAnnotations;

namespace PanMemory.Api.Dtos;

public class HoldingDto
{
    public long Id { get; set; }
    public string FundCode { get; set; } = string.Empty;
    public long PortfolioId { get; set; }
    public DateTime FirstBuyDate { get; set; }
    public decimal TargetMarketValue { get; set; }
    public decimal TolerancePct { get; set; }
    public decimal InitialSnapshotShares { get; set; }
    public decimal InitialSnapshotCostPerShare { get; set; }
    public DateTime InitialSnapshotDate { get; set; }
    public decimal CumulativeDividend { get; set; }
}

public class InitialSnapshotDto
{
    [Required]
    public decimal Shares { get; set; }

    [Required]
    public decimal CostPerShare { get; set; }

    [Required]
    public DateTime Date { get; set; }
}

public class CreateHoldingDto
{
    [Required, StringLength(10)]
    public string FundCode { get; set; } = string.Empty;

    [Required]
    public long PortfolioId { get; set; }

    [Required]
    public DateTime FirstBuyDate { get; set; }

    [Range(0, double.MaxValue)]
    public decimal TargetMarketValue { get; set; }

    [Range(0, 1)]
    public decimal TolerancePct { get; set; }

    [Required]
    public InitialSnapshotDto InitialSnapshot { get; set; } = new();
}

public class UpdateHoldingDto
{
    [Required]
    public DateTime FirstBuyDate { get; set; }

    [Range(0, double.MaxValue)]
    public decimal TargetMarketValue { get; set; }

    [Range(0, 1)]
    public decimal TolerancePct { get; set; }
}

public class UpdateBasePositionDto
{
    [Range(0, double.MaxValue)]
    public decimal TargetMarketValue { get; set; }

    [Range(0, 1)]
    public decimal TolerancePct { get; set; }
}
