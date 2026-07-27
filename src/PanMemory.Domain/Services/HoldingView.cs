namespace PanMemory.Domain.Services;

public class HoldingView
{
    public long HoldingId { get; set; }
    public string FundCode { get; set; } = string.Empty;
    public string FundName { get; set; } = string.Empty;
    public decimal CurrentShares { get; set; }
    public decimal CurrentMarketValue { get; set; }
    public decimal CurrentCost { get; set; }
    public decimal PnlToday { get; set; }
    public decimal PnlTodayPct { get; set; }
    public decimal PnlTotal { get; set; }
    public decimal PnlTotalPct { get; set; }
    public BasePositionView BasePosition { get; set; } = new();
    public DateTime? LatestTransactionDate { get; set; }
    public int TransactionCount { get; set; }
    public DateTime FirstBuyDate { get; set; }
    public int HoldingDays { get; set; }
}

public class BasePositionView
{
    public decimal Target { get; set; }
    public decimal LowerBound { get; set; }
    public decimal UpperBound { get; set; }
    public BasePositionStatus Status { get; set; }
}

public enum BasePositionStatus { InBand, Topup, Takeprofit }
