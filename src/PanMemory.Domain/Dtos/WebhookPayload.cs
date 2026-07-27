namespace PanMemory.Domain.Dtos;

public class WebhookPayload
{
    public string FundName { get; set; } = string.Empty;
    public string FundCode { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;  // topup / takeprofit
    public decimal CurrentValue { get; set; }
    public decimal Threshold { get; set; }
    public decimal DeviationPct { get; set; }
}
