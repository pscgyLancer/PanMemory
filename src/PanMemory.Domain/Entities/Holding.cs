namespace PanMemory.Domain.Entities;

public class Holding
{
    public long Id { get; set; }
    public string FundCode { get; set; } = string.Empty;
    public Fund? Fund { get; set; }
    public long PortfolioId { get; set; }
    public Portfolio? Portfolio { get; set; }
    public DateTime FirstBuyDate { get; set; }
    public decimal TargetMarketValue { get; set; }
    public decimal TolerancePct { get; set; }  // 0.1 = 10%
    public decimal InitialSnapshotShares { get; set; }
    public decimal InitialSnapshotCostPerShare { get; set; }
    public DateTime InitialSnapshotDate { get; set; }
    public decimal CumulativeDividend { get; set; }
    public List<Transaction> Transactions { get; set; } = new();
}
