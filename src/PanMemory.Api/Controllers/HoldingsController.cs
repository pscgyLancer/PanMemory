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
    public async Task<ActionResult<IEnumerable<HoldingDto>>> GetAll(
        [FromQuery] long? portfolioId,
        CancellationToken ct)
    {
        var query = _db.Holdings.AsNoTracking();
        if (portfolioId.HasValue)
        {
            query = query.Where(h => h.PortfolioId == portfolioId.Value);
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
        var fundExists = await _db.Funds.AnyAsync(f => f.Code == dto.FundCode, ct);
        if (!fundExists)
        {
            return BadRequest(new { message = "基金代码不存在，请先通过 /api/funds/{code} 抓取" });
        }

        var portfolioExists = await _db.Portfolios.AnyAsync(p => p.Id == dto.PortfolioId, ct);
        if (!portfolioExists)
        {
            return BadRequest(new { message = "组合不存在" });
        }

        var holding = new Holding
        {
            FundCode = dto.FundCode,
            PortfolioId = dto.PortfolioId,
            FirstBuyDate = dto.FirstBuyDate,
            TargetMarketValue = dto.TargetMarketValue,
            TolerancePct = dto.TolerancePct,
            InitialSnapshotShares = dto.InitialSnapshot.Shares,
            InitialSnapshotCostPerShare = dto.InitialSnapshot.CostPerShare,
            InitialSnapshotDate = dto.InitialSnapshot.Date,
            CumulativeDividend = 0m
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

        holding.FirstBuyDate = dto.FirstBuyDate;
        holding.TargetMarketValue = dto.TargetMarketValue;
        holding.TolerancePct = dto.TolerancePct;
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

    // Task 2.5: BasePosition 设置端点
    [HttpPut("{id:long}/base-position")]
    public async Task<IActionResult> UpdateBasePosition(long id, [FromBody] UpdateBasePositionDto dto, CancellationToken ct)
    {
        if (dto.TolerancePct < 0 || dto.TolerancePct > 1)
        {
            return BadRequest(new { message = "tolerance_pct 必须在 [0, 1] 区间" });
        }

        var holding = await _db.Holdings.FirstOrDefaultAsync(h => h.Id == id, ct);
        if (holding == null) return NotFound();

        holding.TargetMarketValue = dto.TargetMarketValue;
        holding.TolerancePct = dto.TolerancePct;
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    private static HoldingDto ToDto(Holding h) => new()
    {
        Id = h.Id,
        FundCode = h.FundCode,
        PortfolioId = h.PortfolioId,
        FirstBuyDate = h.FirstBuyDate,
        TargetMarketValue = h.TargetMarketValue,
        TolerancePct = h.TolerancePct,
        InitialSnapshotShares = h.InitialSnapshotShares,
        InitialSnapshotCostPerShare = h.InitialSnapshotCostPerShare,
        InitialSnapshotDate = h.InitialSnapshotDate,
        CumulativeDividend = h.CumulativeDividend
    };
}
