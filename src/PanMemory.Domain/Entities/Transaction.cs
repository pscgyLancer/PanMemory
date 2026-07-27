using PanMemory.Domain.Enums;

namespace PanMemory.Domain.Entities;

public class Transaction
{
    public long Id { get; set; }
    public long HoldingId { get; set; }
    public Holding? Holding { get; set; }
    public DateTime Date { get; set; }
    public TransactionType Type { get; set; }
    public decimal Shares { get; set; }  // 申购正, 赎回负
    public decimal PricePerShare { get; set; }
    public decimal Amount { get; set; }
    public decimal Fee { get; set; }
    public string? Note { get; set; }
}
