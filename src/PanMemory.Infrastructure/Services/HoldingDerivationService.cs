using Microsoft.EntityFrameworkCore;
using PanMemory.Domain.Entities;
using PanMemory.Domain.Services;
using PanMemory.Infrastructure.Data;

namespace PanMemory.Infrastructure.Services;

public class HoldingDerivationService : IHoldingDerivationService
{
    private readonly PanMemoryDbContext _db;

    public HoldingDerivationService(PanMemoryDbContext db)
    {
        _db = db;
    }

    public async Task<HoldingView> DeriveAsync(long holdingId, CancellationToken ct = default)
    {
        var holding = await _db.Holdings
            .Include(h => h.Account)
            .Include(h => h.Fund)
            .Include(h => h.Transactions)
            .AsNoTracking()
            .FirstOrDefaultAsync(h => h.Id == holdingId, ct);

        if (holding == null)
        {
            throw new InvalidOperationException($"Holding {holdingId} not found");
        }

        return Derive(holding);
    }

    public async Task<List<HoldingView>> DeriveAllAsync(CancellationToken ct = default)
    {
        var holdings = await _db.Holdings
            .Include(h => h.Account)
            .Include(h => h.Fund)
            .Include(h => h.Transactions)
            .AsNoTracking()
            .ToListAsync(ct);

        return holdings.Select(Derive).ToList();
    }

    private static HoldingView Derive(Holding holding)
    {
        var fund = holding.Fund;
        var today = DateTime.Today;

        // 养基宝模式：currentMarketValue 和 totalPnl 由用户直接录入，不再用 shares×nav 计算
        var currentMarketValue = holding.CurrentMarketValue;
        var pnlTotal = holding.TotalPnl;
        var currentCost = currentMarketValue - pnlTotal;

        // 当日盈亏：用基金最新净值日涨跌幅（LatestChangePct，百分数）反推。
        // currentMarketValue 视为已含当日涨跌，昨日市值 = mv / (1 + pct)。
        // ponytail: 非交易日展示的是最近净值日的涨跌，与养基宝行为一致；升级路径是校验 LatestNavDate == 今天。
        var changeFraction = (fund?.LatestChangePct ?? 0m) / 100m;
        var pnlToday = changeFraction != -1m
            ? currentMarketValue - currentMarketValue / (1 + changeFraction)
            : 0m;
        var pnlTodayPct = changeFraction;

        // shares 仍展示派生值（InitialSnapshot + Σ Transactions）
        var currentShares = holding.InitialSnapshotShares + holding.Transactions.Sum(t => t.Shares);
        var pnlTotalPct = currentCost != 0
            ? pnlTotal / currentCost
            : 0m;

        var transactions = holding.Transactions;
        var latestTransactionDate = transactions.Count != 0
            ? transactions.Max(t => t.Date)
            : (DateTime?)null;

        return new HoldingView
        {
            HoldingId = holding.Id,
            AccountId = holding.AccountId,
            AccountName = holding.Account?.Name ?? string.Empty,
            FundCode = holding.FundCode,
            FundName = fund?.Name ?? string.Empty,
            CurrentShares = currentShares,
            CurrentMarketValue = currentMarketValue,
            CurrentCost = currentCost,
            PnlToday = pnlToday,
            PnlTodayPct = pnlTodayPct,
            PnlTotal = pnlTotal,
            PnlTotalPct = pnlTotalPct,
            LatestTransactionDate = latestTransactionDate,
            TransactionCount = transactions.Count,
            FirstBuyDate = holding.FirstBuyDate,
            HoldingDays = (today - holding.FirstBuyDate).Days
        };
    }
}
