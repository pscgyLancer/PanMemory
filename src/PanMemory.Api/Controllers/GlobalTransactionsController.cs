using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PanMemory.Api.Dtos;
using PanMemory.Domain.Enums;
using PanMemory.Infrastructure.Data;

namespace PanMemory.Api.Controllers;

/// <summary>ADR-0014: 全局交易流水，跨持仓查询</summary>
[ApiController]
[Route("api/transactions")]
[Authorize]
public class GlobalTransactionsController : ControllerBase
{
    private readonly PanMemoryDbContext _db;

    public GlobalTransactionsController(PanMemoryDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<GlobalTransactionDto>>> GetAll(
        [FromQuery] string? fundCode,
        [FromQuery] TransactionType? type,
        CancellationToken ct)
    {
        var query = _db.Transactions
            .AsNoTracking()
            .Include(t => t.Holding)!.ThenInclude(h => h.Fund)
            .Include(t => t.Holding)!.ThenInclude(h => h.Account)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(fundCode))
            query = query.Where(t => t.Holding!.FundCode == fundCode);

        if (type.HasValue)
            query = query.Where(t => t.Type == type.Value);

        var list = await query
            .OrderByDescending(t => t.Date)
            .ThenByDescending(t => t.Id)
            .Select(t => new GlobalTransactionDto
            {
                Id = t.Id,
                HoldingId = t.HoldingId,
                FundCode = t.Holding!.FundCode,
                FundName = t.Holding.Fund != null ? t.Holding.Fund.Name : t.Holding.FundCode,
                AccountName = t.Holding.Account != null ? t.Holding.Account.Name : "",
                Date = t.Date,
                Type = t.Type,
                Shares = t.Shares,
                PricePerShare = t.PricePerShare,
                Amount = t.Amount,
                Fee = t.Fee,
                Note = t.Note
            })
            .ToListAsync(ct);

        return Ok(list);
    }
}
