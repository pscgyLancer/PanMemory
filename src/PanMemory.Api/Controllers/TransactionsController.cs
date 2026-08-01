using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PanMemory.Api.Dtos;
using PanMemory.Domain.Entities;
using PanMemory.Domain.Enums;
using PanMemory.Infrastructure.Data;

namespace PanMemory.Api.Controllers;

[ApiController]
[Route("api/holdings/{holdingId:long}/transactions")]
[Authorize]
public class TransactionsController : ControllerBase
{
    private readonly PanMemoryDbContext _db;

    public TransactionsController(PanMemoryDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<TransactionDto>>> GetAll(long holdingId, CancellationToken ct)
    {
        var holdingExists = await _db.Holdings.AnyAsync(h => h.Id == holdingId, ct);
        if (!holdingExists) return NotFound(new { message = "持仓不存在" });

        var list = await _db.Transactions
            .AsNoTracking()
            .Where(t => t.HoldingId == holdingId)
            .OrderByDescending(t => t.Date)
            .Select(t => ToDto(t))
            .ToListAsync(ct);
        return Ok(list);
    }

    [HttpPost]
    public async Task<ActionResult<TransactionDto>> Create(
        long holdingId,
        [FromBody] CreateTransactionDto dto,
        CancellationToken ct)
    {
        var holding = await _db.Holdings.FirstOrDefaultAsync(h => h.Id == holdingId, ct);
        if (holding == null) return NotFound(new { message = "持仓不存在" });

        // DTO 层校验：申购 shares > 0，赎回 shares < 0
        switch (dto.Type)
        {
            case TransactionType.Purchase when dto.Shares <= 0:
                return BadRequest(new { message = "申购时 shares 必须为正数" });
            case TransactionType.Redemption when dto.Shares >= 0:
                return BadRequest(new { message = "赎回时 shares 必须为负数" });
        }

        var txn = new Transaction
        {
            HoldingId = holdingId,
            Date = dto.Date,
            Type = dto.Type,
            Shares = dto.Shares,
            PricePerShare = dto.PricePerShare,
            Amount = dto.Amount,
            Fee = dto.Fee,
            Note = dto.Note
        };

        _db.Transactions.Add(txn);

        // ADR-0014: 交易驱动持仓变化
        ApplyToHolding(holding, txn);

        await _db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetAll), new { holdingId }, ToDto(txn));
    }

    [HttpDelete("{txnId:long}")]
    public async Task<IActionResult> Delete(long holdingId, long txnId, CancellationToken ct)
    {
        var txn = await _db.Transactions
            .FirstOrDefaultAsync(t => t.Id == txnId && t.HoldingId == holdingId, ct);
        if (txn == null) return NotFound();

        _db.Transactions.Remove(txn);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>ADR-0014: 交易驱动持仓变化</summary>
    private static void ApplyToHolding(Holding h, Transaction t)
    {
        switch (t.Type)
        {
            case TransactionType.Purchase:
                h.CurrentMarketValue += t.Amount;
                break;
            case TransactionType.Redemption:
                var oldMV = h.CurrentMarketValue;
                h.CurrentMarketValue -= t.Amount;
                // 按比例回收收益（加权平均法）
                if (oldMV != 0)
                    h.TotalPnl *= h.CurrentMarketValue / oldMV;
                break;
            case TransactionType.DividendReinvest:
                h.CurrentMarketValue += t.Amount;
                h.TotalPnl += t.Amount;
                break;
            case TransactionType.ManualDividend:
                h.TotalPnl += t.Amount;
                break;
        }
        h.UpdatedAt = DateTime.UtcNow;
    }

    private static TransactionDto ToDto(Transaction t) => new()
    {
        Id = t.Id,
        HoldingId = t.HoldingId,
        Date = t.Date,
        Type = t.Type,
        Shares = t.Shares,
        PricePerShare = t.PricePerShare,
        Amount = t.Amount,
        Fee = t.Fee,
        Note = t.Note
    };
}
