using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PanMemory.Api.Dtos;
using PanMemory.Domain.Entities;
using PanMemory.Domain.Services;
using PanMemory.Infrastructure.Data;

namespace PanMemory.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class HoldingsController : ControllerBase
{
    private readonly PanMemoryDbContext _db;
    private readonly IHoldingDerivationService _derivationService;

    public HoldingsController(PanMemoryDbContext db, IHoldingDerivationService derivationService)
    {
        _db = db;
        _derivationService = derivationService;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<HoldingDto>>> GetAll([FromQuery] long? accountId, CancellationToken ct)
    {
        var query = _db.Holdings.AsNoTracking();
        if (accountId.HasValue)
        {
            query = query.Where(h => h.AccountId == accountId.Value);
        }

        var list = await query
            .Select(h => ToDto(h))
            .ToListAsync(ct);
        return Ok(list);
    }

    [HttpGet("{id:long}")]
    public async Task<ActionResult<HoldingDto>> Get(long id, CancellationToken ct)
    {
        var holding = await _db.Holdings.AsNoTracking().FirstOrDefaultAsync(h => h.Id == id, ct);
        if (holding == null) return NotFound();
        return Ok(ToDto(holding));
    }

    /// <summary>批量返回全部持仓的派生视图，替代逐条 {id}/current</summary>
    [HttpGet("current")]
    public async Task<ActionResult<List<HoldingView>>> GetAllCurrent(CancellationToken ct)
    {
        var views = await _derivationService.DeriveAllAsync(ct);
        return Ok(views);
    }

    [HttpGet("{id:long}/current")]
    public async Task<ActionResult<HoldingView>> GetCurrent(long id, CancellationToken ct)
    {
        try
        {
            var view = await _derivationService.DeriveAsync(id, ct);
            return Ok(view);
        }
        catch (InvalidOperationException)
        {
            return NotFound();
        }
    }

    [HttpPost]
    public async Task<ActionResult<HoldingDto>> Create([FromBody] CreateHoldingDto dto, CancellationToken ct)
    {
        // 校验账户存在
        var accountExists = await _db.Accounts.AnyAsync(a => a.Id == dto.AccountId, ct);
        if (!accountExists)
        {
            return BadRequest(new { message = "账户不存在" });
        }

        // 同一账户下基金不能重复
        var duplicate = await _db.Holdings.AnyAsync(h => h.AccountId == dto.AccountId && h.FundCode == dto.FundCode, ct);
        if (duplicate)
        {
            return Conflict(new { message = "该账户下已存在此基金持仓" });
        }

        var fund = await _db.Funds.FirstOrDefaultAsync(f => f.Code == dto.FundCode, ct);
        if (fund == null)
        {
            return BadRequest(new { message = "基金代码不存在，请先通过 /api/funds/{code} 抓取" });
        }

        var latestNav = fund.LatestNav;
        if (latestNav <= 0)
        {
            return BadRequest(new { message = "基金最新净值为 0，无法反推份额。请等待净值同步。" });
        }

        // 养基宝模式：根据 currentMarketValue 和 totalPnl 反推期初快照
        // shares = currentMarketValue / latestNav
        // totalCost = currentMarketValue - totalPnl
        // costPerShare = totalCost / shares
        var shares = dto.CurrentMarketValue / latestNav;
        var totalCost = dto.CurrentMarketValue - dto.TotalPnl;
        var costPerShare = shares != 0 ? totalCost / shares : 0m;

        var holding = new Holding
        {
            AccountId = dto.AccountId,
            FundCode = dto.FundCode,
            FirstBuyDate = dto.FirstBuyDate,
            InitialSnapshotShares = shares,
            InitialSnapshotCostPerShare = costPerShare,
            InitialSnapshotDate = DateTime.Today,
            CumulativeDividend = 0m,
            CurrentMarketValue = dto.CurrentMarketValue,
            TotalPnl = dto.TotalPnl,
            UpdatedAt = DateTime.UtcNow
        };

        _db.Holdings.Add(holding);
        await _db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(Get), new { id = holding.Id }, ToDto(holding));
    }

    [HttpPut("{id:long}")]
    public async Task<IActionResult> Update(long id, [FromBody] UpdateHoldingDto dto, CancellationToken ct)
    {
        var holding = await _db.Holdings.FirstOrDefaultAsync(h => h.Id == id, ct);
        if (holding == null) return NotFound();

        var fund = await _db.Funds.FirstOrDefaultAsync(f => f.Code == holding.FundCode, ct);
        if (fund == null || fund.LatestNav <= 0)
        {
            return BadRequest(new { message = "基金净值缺失，无法反推" });
        }

        // 反推 shares/costPerShare
        var shares = dto.CurrentMarketValue / fund.LatestNav;
        var totalCost = dto.CurrentMarketValue - dto.TotalPnl;
        var costPerShare = shares != 0 ? totalCost / shares : 0m;

        holding.InitialSnapshotShares = shares;
        holding.InitialSnapshotCostPerShare = costPerShare;
        holding.InitialSnapshotDate = DateTime.Today;
        holding.CurrentMarketValue = dto.CurrentMarketValue;
        holding.TotalPnl = dto.TotalPnl;
        holding.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        var holding = await _db.Holdings.FirstOrDefaultAsync(h => h.Id == id, ct);
        if (holding == null) return NotFound();

        _db.Holdings.Remove(holding);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    private static HoldingDto ToDto(Holding h) => new()
    {
        Id = h.Id,
        AccountId = h.AccountId,
        FundCode = h.FundCode,
        FirstBuyDate = h.FirstBuyDate,
        InitialSnapshotShares = h.InitialSnapshotShares,
        InitialSnapshotCostPerShare = h.InitialSnapshotCostPerShare,
        InitialSnapshotDate = h.InitialSnapshotDate,
        CumulativeDividend = h.CumulativeDividend,
        CurrentMarketValue = h.CurrentMarketValue,
        TotalPnl = h.TotalPnl,
        UpdatedAt = h.UpdatedAt
    };
}
