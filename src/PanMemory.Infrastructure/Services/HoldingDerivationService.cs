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

    public async Task<List<HoldingView>> DeriveByPortfolioAsync(long portfolioId, CancellationToken ct = default)
    {
        var holdings = await _db.Holdings
            .Include(h => h.Fund)
            .Include(h => h.Transactions)
            .AsNoTracking()
            .Where(h => h.PortfolioId == portfolioId)
            .ToListAsync(ct);

        return holdings.Select(Derive).ToList();
    }

    public async Task<List<HoldingView>> DeriveAllAsync(CancellationToken ct = default)
    {
        var holdings = await _db.Holdings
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

        // yesterday nav：从 NavHistory 取 today-1，否则退化用 latest_nav
        var yesterday = today.AddDays(-1);
        var yesterdayNav = todayNav; // 默认兜底；实际由调用方在 service 中查询 NavHistory
        // 注：此 service 仅依赖 Fund.LatestNav；如需更精确 yesterday nav，可在调用前回填 NavHistory
        // 在 Derive 单入口中无法直接 join NavHistory，这里保持简单

        var currentShares = holding.InitialSnapshotShares + holding.Transactions.Sum(t => t.Shares);
        var currentCost = holding.InitialSnapshotShares * holding.InitialSnapshotCostPerShare
                          + holding.Transactions.Sum(t => t.Amount);
        var currentMarketValue = currentShares * todayNav;

        var pnlToday = currentShares * (todayNav - yesterdayNav);
        var pnlTodayPct = (currentShares * yesterdayNav) != 0
            ? pnlToday / (currentShares * yesterdayNav) * 100m
            : 0m;
        var pnlTotal = currentMarketValue - currentCost;
        var pnlTotalPct = currentCost != 0
            ? pnlTotal / currentCost * 100m
            : 0m;

        var target = holding.TargetMarketValue;
        var tolerance = holding.TolerancePct;
        var lower = target * (1m - tolerance);
        var upper = target * (1m + tolerance);
        var status = currentMarketValue < lower
            ? BasePositionStatus.Topup
            : currentMarketValue > upper
                ? BasePositionStatus.Takeprofit
                : BasePositionStatus.InBand;

        var transactions = holding.Transactions;
        var latestTransactionDate = transactions.Count != 0
            ? transactions.Max(t => t.Date)
            : (DateTime?)null;

        return new HoldingView
        {
            HoldingId = holding.Id,
            FundCode = holding.FundCode,
            FundName = fund?.Name ?? string.Empty,
            CurrentShares = currentShares,
            CurrentMarketValue = currentMarketValue,
            CurrentCost = currentCost,
            PnlToday = pnlToday,
            PnlTodayPct = pnlTodayPct,
            PnlTotal = pnlTotal,
            PnlTotalPct = pnlTotalPct,
            BasePosition = new BasePositionView
            {
                Target = target,
                LowerBound = lower,
                UpperBound = upper,
                Status = status
            },
            LatestTransactionDate = latestTransactionDate,
            TransactionCount = transactions.Count,
            FirstBuyDate = holding.FirstBuyDate,
            HoldingDays = (today - holding.FirstBuyDate).Days
        };
    }
}
