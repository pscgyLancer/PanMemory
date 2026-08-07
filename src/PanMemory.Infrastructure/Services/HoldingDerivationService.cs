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

        var navData = await LoadNavDataAsync([holding], ct);
        return Derive(holding, navData);
    }

    public async Task<List<HoldingView>> DeriveAllAsync(CancellationToken ct = default)
    {
        var holdings = await _db.Holdings
            .Include(h => h.Account)
            .Include(h => h.Fund)
            .Include(h => h.Transactions)
            .AsNoTracking()
            .ToListAsync(ct);

        var navData = await LoadNavDataAsync(holdings, ct);
        return holdings.Select(h => Derive(h, navData)).ToList();
    }

    private async Task<NavPeriodData?> LoadNavDataAsync(List<Holding> holdings, CancellationToken ct)
    {
        var today = DateTime.Today;
        var weekStart = today.AddDays(-((int)today.DayOfWeek - (int)DayOfWeek.Monday));
        var monthStart = new DateTime(today.Year, today.Month, 1);
        var yearStart = new DateTime(today.Year, 1, 1);

        var fundCodes = holdings.Select(h => h.FundCode).Distinct().ToList();

        var allNavs = await _db.NavHistories
            .AsNoTracking()
            .Where(n => fundCodes.Contains(n.FundCode) && n.Date >= yearStart)
            .ToListAsync(ct);

        var navByFund = allNavs
            .GroupBy(n => n.FundCode)
            .ToDictionary(g => g.Key, g => g.OrderBy(n => n.Date).ToList());

        return new NavPeriodData(navByFund, weekStart, monthStart, yearStart);
    }

    private static HoldingView Derive(Holding holding, NavPeriodData? navData = null)
    {
        var fund = holding.Fund;
        var today = DateTime.Today;

        // 养基宝模式：currentMarketValue 和 totalPnl 由用户直接录入，不再用 shares×nav 计算
        var currentMarketValue = holding.CurrentMarketValue;
        var pnlTotal = holding.TotalPnl;
        var currentCost = currentMarketValue - pnlTotal;

        // 当日盈亏：用真实净值涨跌幅（LatestNavChangePct）计算，仅当今日净值已更新时有值。
        var navChangePct = fund?.LatestNavChangePct;
        var pnlToday = 0m;
        var pnlTodayPct = 0m;
        if (navChangePct.HasValue)
        {
            var changeFraction = navChangePct.Value / 100m;
            pnlToday = changeFraction != -1m
                ? currentMarketValue - currentMarketValue / (1 + changeFraction)
                : 0m;
            pnlTodayPct = changeFraction;
        }

        // 估算盈亏：用估算涨幅（LatestChangePct）计算，盘中实时更新。
        var estChangeFraction = (fund?.LatestChangePct ?? 0m) / 100m;
        var estimatedPnlToday = estChangeFraction != -1m
            ? currentMarketValue - currentMarketValue / (1 + estChangeFraction)
            : 0m;
        var estimatedPnlTodayPct = estChangeFraction;

        // shares 仍展示派生值（InitialSnapshot + Σ Transactions）
        var currentShares = holding.InitialSnapshotShares + holding.Transactions.Sum(t => t.Shares);
        var pnlTotalPct = currentCost != 0
            ? pnlTotal / currentCost
            : 0m;

        var transactions = holding.Transactions;
        var latestTransactionDate = transactions.Count != 0
            ? transactions.Max(t => t.Date)
            : (DateTime?)null;

        // 周期收益（本周/本月/今年）
        (decimal weekReturn, decimal weekReturnPct) = (0, 0);
        (decimal monthReturn, decimal monthReturnPct) = (0, 0);
        (decimal yearReturn, decimal yearReturnPct) = (0, 0);

        if (navData?.NavByFund.TryGetValue(holding.FundCode, out var navs) == true)
        {
            (weekReturn, weekReturnPct) = CalculatePeriodReturn(holding, currentMarketValue, navs, navData.WeekStart);
            (monthReturn, monthReturnPct) = CalculatePeriodReturn(holding, currentMarketValue, navs, navData.MonthStart);
            (yearReturn, yearReturnPct) = CalculatePeriodReturn(holding, currentMarketValue, navs, navData.YearStart);
        }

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
            LatestEstimation = fund?.LatestEstimation,
            PnlToday = pnlToday,
            PnlTodayPct = pnlTodayPct,
            EstimatedPnlToday = estimatedPnlToday,
            EstimatedPnlTodayPct = estimatedPnlTodayPct,
            PnlTotal = pnlTotal,
            PnlTotalPct = pnlTotalPct,
            WeekReturn = weekReturn,
            WeekReturnPct = weekReturnPct,
            MonthReturn = monthReturn,
            MonthReturnPct = monthReturnPct,
            YearReturn = yearReturn,
            YearReturnPct = yearReturnPct,
            LatestTransactionDate = latestTransactionDate,
            TransactionCount = transactions.Count,
            FirstBuyDate = holding.FirstBuyDate,
            HoldingDays = (today - holding.FirstBuyDate).Days
        };
    }

    /// <summary>周期收益金额及百分比 = 当前市值 - 周期起始日持有份额 × 当日净值</summary>
    private static (decimal returnAmt, decimal returnPct) CalculatePeriodReturn(
        Holding holding,
        decimal currentMarketValue,
        List<NavHistory> navs,
        DateTime periodStart)
    {
        var startNav = navs.LastOrDefault(n => n.Date <= periodStart)?.UnitNav;
        if (startNav == null || startNav == 0) return (0, 0);

        var sharesAtStart = holding.InitialSnapshotShares +
            holding.Transactions.Where(t => t.Date < periodStart).Sum(t => t.Shares);

        var beginningMarketValue = sharesAtStart * startNav.Value;
        if (beginningMarketValue == 0) return (0, 0);

        var returnAmt = currentMarketValue - beginningMarketValue;
        var returnPct = returnAmt / beginningMarketValue;
        return (returnAmt, returnPct);
    }

    private sealed record NavPeriodData(
        Dictionary<string, List<NavHistory>> NavByFund,
        DateTime WeekStart,
        DateTime MonthStart,
        DateTime YearStart);
}
