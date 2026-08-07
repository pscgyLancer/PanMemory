using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PanMemory.Api.Dtos;
using PanMemory.Domain.Entities;
using PanMemory.Domain.Enums;
using PanMemory.Domain.Services;
using PanMemory.Infrastructure.Data;

namespace PanMemory.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class FundsController : ControllerBase
{
    private readonly PanMemoryDbContext _db;
    private readonly IFundNavClient _fundNavClient;
    private readonly Infrastructure.Services.IFundSyncService _syncService;

    public FundsController(PanMemoryDbContext db, IFundNavClient fundNavClient,
        Infrastructure.Services.IFundSyncService syncService)
    {
        _db = db;
        _fundNavClient = fundNavClient;
        _syncService = syncService;
    }

    /// <summary>手动刷新全部基金的最新净值与涨跌幅</summary>
    [HttpPost("sync")]
    public async Task<IActionResult> Sync(CancellationToken ct)
    {
        await _syncService.SyncEstimationAsync(ct);
        return NoContent();
    }

    [HttpGet("{code}")]
    public async Task<ActionResult<FundDto>> Get(string code, CancellationToken ct)
    {
        var fund = await _db.Funds.AsNoTracking().FirstOrDefaultAsync(f => f.Code == code, ct);
        if (fund == null)
        {
            // 尝试从东方财富抓取并写入
            fund = await TryFetchAndSaveAsync(code, ct);
            if (fund == null) return NotFound(new { message = "基金不存在且无法从远端抓取" });
        }

        return Ok(ToDto(fund));
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<FundDto>>> Search(
        [FromQuery] string? keyword,
        CancellationToken ct)
    {
        var query = _db.Funds.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            query = query.Where(f => f.Code.Contains(keyword) || f.Name.Contains(keyword));
        }

        var list = await query
            .Select(f => ToDto(f))
            .ToListAsync(ct);
        return Ok(list);
    }

    [HttpPost]
    public async Task<ActionResult<FundDto>> Create([FromBody] CreateFundDto dto, CancellationToken ct)
    {
        var exists = await _db.Funds.AnyAsync(f => f.Code == dto.Code, ct);
        if (exists) return Conflict(new { message = "基金代码已存在" });

        var fund = new Fund
        {
            Code = dto.Code,
            Name = dto.Name,
            Type = dto.Type
        };
        _db.Funds.Add(fund);
        await _db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(Get), new { code = fund.Code }, ToDto(fund));
    }

    private async Task<Fund?> TryFetchAndSaveAsync(string code, CancellationToken ct)
    {
        try
        {
            var estimation = await _fundNavClient.GetEstimationAsync(code, ct);
            if (estimation == null) return null;

            var fund = new Fund
            {
                Code = estimation.FundCode,
                Name = estimation.Name,
                Type = FundType.Mixed, // 默认类型，远端接口未提供类型
                LatestNav = estimation.LastNav,
                LatestNavDate = estimation.LastNavDate == default ? null : estimation.LastNavDate,
                LatestEstimation = estimation.EstimatedNav,
                LatestEstimationTime = estimation.EstimatedTime,
                LatestChangePct = estimation.EstimatedChangePct
            };

            _db.Funds.Add(fund);
            await _db.SaveChangesAsync(ct);
            return fund;
        }
        catch
        {
            return null;
        }
    }

    private static FundDto ToDto(Fund f) => new()
    {
        Code = f.Code,
        Name = f.Name,
        Type = f.Type,
        LatestNav = f.LatestNav,
        LatestNavDate = f.LatestNavDate,
        LatestEstimation = f.LatestEstimation,
        LatestEstimationTime = f.LatestEstimationTime,
        LatestChangePct = f.LatestChangePct,
        LatestNavChangePct = f.LatestNavChangePct,
        PreviousChangePct = f.PreviousChangePct
    };
}
