using System.ComponentModel.DataAnnotations;
using PanMemory.Domain.Enums;

namespace PanMemory.Api.Dtos;

public class TransactionDto
{
    public long Id { get; set; }
    public long HoldingId { get; set; }
    public DateTime Date { get; set; }
    public TransactionType Type { get; set; }
    public decimal Shares { get; set; }
    public decimal PricePerShare { get; set; }
    public decimal Amount { get; set; }
    public decimal Fee { get; set; }
    public string? Note { get; set; }
}

public class CreateTransactionDto
{
    [Required]
    public DateTime Date { get; set; }

    [Required]
    public TransactionType Type { get; set; }

    [Required]
    public decimal Shares { get; set; }

    [Required]
    public decimal PricePerShare { get; set; }

    public decimal Amount { get; set; }

    public decimal Fee { get; set; }

    [StringLength(500)]
    public string? Note { get; set; }
}

/// <summary>全局交易流水（含基金/账户信息）</summary>
public class GlobalTransactionDto
{
    public long Id { get; set; }
    public long HoldingId { get; set; }
    public string FundCode { get; set; } = string.Empty;
    public string FundName { get; set; } = string.Empty;
    public string AccountName { get; set; } = string.Empty;
    public DateTime Date { get; set; }
    public TransactionType Type { get; set; }
    public decimal Shares { get; set; }
    public decimal PricePerShare { get; set; }
    public decimal Amount { get; set; }
    public decimal Fee { get; set; }
    public string? Note { get; set; }
}
