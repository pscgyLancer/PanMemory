namespace PanMemory.Domain.Entities;

public class Holding
{
    public long Id { get; set; }
    public long AccountId { get; set; }
    public Account? Account { get; set; }
    public string FundCode { get; set; } = string.Empty;
    public Fund? Fund { get; set; }
    public DateTime FirstBuyDate { get; set; }
    public decimal InitialSnapshotShares { get; set; }
    public decimal InitialSnapshotCostPerShare { get; set; }
    public DateTime InitialSnapshotDate { get; set; }
    public decimal CumulativeDividend { get; set; }
    // 养基宝模式：用户直接录入当前持有金额和累计收益，shares/costPerShare 由后端反推
    public decimal CurrentMarketValue { get; set; }
    public decimal TotalPnl { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public List<Transaction> Transactions { get; set; } = new();
}
