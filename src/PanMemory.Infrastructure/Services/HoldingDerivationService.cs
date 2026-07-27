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
        var todayNav = fund?.LatestNav ?? 0m;
        var today = DateTime.Today;

        // 养基宝模式：currentMarketValue 和 totalPnl 由用户直接录入，不再用 shares×nav 计算
        var currentMarketValue = holding.CurrentMarketValue;
        var pnlTotal = holding.TotalPnl;
        var currentCost = currentMarketValue - pnlTotal;

        // 当日盈亏 = 当前市值 - 昨日市值（用 todayNav 反推昨日市值近似）
        // shares = currentMarketValue / todayNav，pnlToday = shares * (todayNav - yesterdayNav)
        // ponytail: 简化为用 currentMarketValue 和 yesterdayNav 反推；若今日净值未更新，pnlToday = 0
        var pnlToday = 0m;
        var pnlTodayPct = 0m;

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
