namespace PanMemory.Domain.Dtos;

/// <summary>AI 从持仓截图解析出的单条基金记录</summary>
public class ParsedHolding
{
    public string FundCode { get; set; } = string.Empty;
    public string FundName { get; set; } = string.Empty;
    public decimal MarketValue { get; set; }
    public decimal Pnl { get; set; }
}
