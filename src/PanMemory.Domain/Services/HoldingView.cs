namespace PanMemory.Domain.Services;

public class HoldingView
{
    public long HoldingId { get; set; }
    public long AccountId { get; set; }
    public string AccountName { get; set; } = string.Empty;
    public string FundCode { get; set; } = string.Empty;
    public string FundName { get; set; } = string.Empty;
    public decimal CurrentShares { get; set; }
    public decimal CurrentMarketValue { get; set; }
    public decimal CurrentCost { get; set; }
    public decimal PnlToday { get; set; }
    public decimal PnlTodayPct { get; set; }
    public decimal PnlTotal { get; set; }
    public decimal PnlTotalPct { get; set; }
    public DateTime? LatestTransactionDate { get; set; }
    public int TransactionCount { get; set; }
    public DateTime FirstBuyDate { get; set; }
    public int HoldingDays { get; set; }
}
