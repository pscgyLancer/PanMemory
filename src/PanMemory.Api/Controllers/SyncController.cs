using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PanMemory.Api.Dtos;
using PanMemory.Domain.Entities;
using PanMemory.Domain.Enums;
using PanMemory.Domain.Services;
using PanMemory.Infrastructure.Data;

namespace PanMemory.Api.Controllers;

/// <summary>ADR-0014: 截图批量同步持仓（养基宝式）</summary>
[ApiController]
[Route("api/sync")]
[Authorize]
public class SyncController : ControllerBase
{
    private readonly PanMemoryDbContext _db;
    private readonly IAiService _aiService;
    private readonly IFundNavClient _fundNavClient;

    public SyncController(PanMemoryDbContext db, IAiService aiService, IFundNavClient fundNavClient)
    {
        _db = db;
        _aiService = aiService;
        _fundNavClient = fundNavClient;
    }

    /// <summary>上传持仓截图，AI 解析并匹配现有持仓</summary>
    [HttpPost("parse")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<ActionResult<SyncParseResultDto>> Parse(
        IFormFile image,
        [FromForm] long accountId,
        CancellationToken ct)
    {
        if (image == null || image.Length == 0)
            return BadRequest(new { message = "请上传图片" });

        var accountExists = await _db.Accounts.AnyAsync(a => a.Id == accountId, ct);
        if (!accountExists) return BadRequest(new { message = "账户不存在" });

        byte[] bytes;
        using (var ms = new MemoryStream())
        {
            await image.CopyToAsync(ms, ct);
            bytes = ms.ToArray();
        }

        var parsed = await _aiService.ParseHoldingsScreenshotAsync(bytes, image.ContentType, ct);

        var codes = parsed.Select(p => p.FundCode)
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Distinct()
            .ToList();
        var existing = await _db.Holdings.AsNoTracking()
            .Where(h => h.AccountId == accountId && codes.Contains(h.FundCode))
            .ToDictionaryAsync(h => h.FundCode, h => h.Id, ct);

        var items = parsed.Select(p =>
        {
            existing.TryGetValue(p.FundCode, out var hid);
            return new SyncParseItemDto
            {
                FundCode = p.FundCode,
                FundName = p.FundName,
                MarketValue = p.MarketValue,
                Pnl = p.Pnl,
                HoldingId = hid == 0 ? null : hid,
                Exists = hid != 0,
            };
        }).ToList();

        return Ok(new SyncParseResultDto { Items = items });
    }

    /// <summary>批量应用解析结果（更新已有 / 新建）</summary>
    [HttpPost("apply")]
    public async Task<ActionResult<SyncApplyResultDto>> Apply(
        [FromBody] SyncApplyDto dto,
        CancellationToken ct)
    {
        var account = await _db.Accounts.FirstOrDefaultAsync(a => a.Id == dto.AccountId, ct);
        if (account == null) return BadRequest(new { message = "账户不存在" });

        var result = new SyncApplyResultDto();

        foreach (var item in dto.Items)
        {
            if (item.Action == "skip")
            {
                result.Skipped++;
                continue;
            }

            if (item.Action == "update" && item.HoldingId.HasValue)
            {
                var holding = await _db.Holdings.FirstOrDefaultAsync(h => h.Id == item.HoldingId.Value, ct);
                if (holding == null)
                {
                    result.Errors.Add($"{item.FundCode}: 持仓不存在");
                    continue;
                }
                holding.CurrentMarketValue = item.MarketValue;
                holding.TotalPnl = item.Pnl;
                holding.UpdatedAt = DateTime.UtcNow;
                result.Updated++;
            }
            else if (item.Action == "create")
            {
                var created = await TryCreateHoldingAsync(dto.AccountId, item, ct);
                if (created != null) result.Created++;
                else result.Errors.Add($"{item.FundCode}: 创建失败（基金不存在或已持有）");
            }
        }

        await _db.SaveChangesAsync(ct);
        return Ok(result);
    }

    private async Task<Holding?> TryCreateHoldingAsync(long accountId, SyncApplyItemDto item, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(item.FundCode)) return null;

        var fund = await _db.Funds.FirstOrDefaultAsync(f => f.Code == item.FundCode, ct);
        if (fund == null)
        {
            fund = await TryFetchFundAsync(item.FundCode, ct);
            if (fund == null) return null;
        }

        var duplicate = await _db.Holdings.AnyAsync(h => h.AccountId == accountId && h.FundCode == item.FundCode, ct);
        if (duplicate) return null;

        // 有最新净值则反推份额，否则为 0（后续可通过交易累加）
        var shares = fund.LatestNav > 0 ? item.MarketValue / fund.LatestNav : 0m;
        var totalCost = item.MarketValue - item.Pnl;
        var costPerShare = shares != 0 ? totalCost / shares : 0m;

        var holding = new Holding
        {
            AccountId = accountId,
            FundCode = item.FundCode,
            FirstBuyDate = DateTime.Today,
            InitialSnapshotShares = shares,
            InitialSnapshotCostPerShare = costPerShare,
            InitialSnapshotDate = DateTime.Today,
            CumulativeDividend = 0m,
            CurrentMarketValue = item.MarketValue,
            TotalPnl = item.Pnl,
            UpdatedAt = DateTime.UtcNow,
        };
        _db.Holdings.Add(holding);
        return holding;
    }

    // ponytail: 与 FundsController.TryFetchAndSaveAsync 重复；升级路径是抽取为共享的 IFundProvisionService
    private async Task<Fund?> TryFetchFundAsync(string code, CancellationToken ct)
    {
        try
        {
            var estimation = await _fundNavClient.GetEstimationAsync(code, ct);
            if (estimation == null) return null;

            var fund = new Fund
            {
                Code = estimation.FundCode,
                Name = estimation.Name,
                Type = FundType.Mixed,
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
}
