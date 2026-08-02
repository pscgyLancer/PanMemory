using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PanMemory.Domain.Entities;
using PanMemory.Domain.Services;
using PanMemory.Infrastructure.Data;

namespace PanMemory.Infrastructure.Services;

public interface IFundSyncService
{
    Task SyncEstimationAsync(CancellationToken ct = default);
    Task SyncDailyNavAsync(CancellationToken ct = default);
    Task BackfillHistoryAsync(string fundCode, DateTime startDate, DateTime endDate, CancellationToken ct = default);
}

public class FundSyncService : IFundSyncService
{
    private readonly PanMemoryDbContext _db;
    private readonly IFundNavClient _client;
    private readonly IFundEstimationClient _estimationClient;
    private readonly IQdiiEstimationService _qdiiEstimation;
    private readonly IWorkdayCalendar _calendar;
    private readonly ILogger<FundSyncService> _logger;

    public FundSyncService(PanMemoryDbContext db, IFundNavClient client,
        IFundEstimationClient estimationClient, IQdiiEstimationService qdiiEstimation,
        IWorkdayCalendar calendar, ILogger<FundSyncService> logger)
    {
        _db = db;
        _client = client;
        _estimationClient = estimationClient;
        _qdiiEstimation = qdiiEstimation;
        _calendar = calendar;
        _logger = logger;
    }

    public async Task SyncEstimationAsync(CancellationToken ct = default)
    {
        // 非交易日无盘中估值，跳过以免把每日涨幅（LatestChangePct）清零
        if (!_calendar.IsWorkday(DateTime.Today))
        {
            _logger.LogInformation("Skip estimation sync: {Date} is not a trading day", DateTime.Today);
            return;
        }

        var funds = await _db.Funds.ToListAsync(ct);
        _logger.LogInformation("Syncing estimation for {Count} funds", funds.Count);

        var codes = funds.Select(f => f.Code).ToList();

        // 1. 新浪盘中估值（批量，42/66 基金有今日估值）
        var estimations = await _estimationClient.GetEstimationsAsync(codes, ct);
        var today = DateTime.Today;
        var byCode = estimations
            .Where(e => e.EstimatedTime?.Date == today)
            .ToDictionary(e => e.FundCode);

        // 2. 天天基金 FundMNFInfo 批量（2 次请求覆盖全部基金，含 QDII 净值涨跌）
        var batchNavs = await _client.GetBatchEstimationsAsync(codes, ct);
        var navByCode = batchNavs.ToDictionary(e => e.FundCode);

        // 3. QDII 自算估值（无盘中估值的 QDII 基金，通过持仓+股票行情加权）
        var qdiiCodes = funds.Where(f => f.Name.Contains("QDII") && !byCode.ContainsKey(f.Code))
            .Select(f => f.Code).ToList();
        var qdiiEstimates = qdiiCodes.Count > 0
            ? await _qdiiEstimation.EstimateBatchAsync(qdiiCodes, ct)
            : new Dictionary<string, decimal>();

        var updated = 0;
        var fallback = 0;
        var qdiiEstimated = 0;
        foreach (var fund in funds)
        {
            if (byCode.TryGetValue(fund.Code, out var est))
            {
                // 新浪有今日估值 → 实时估值
                fund.LatestEstimation = est.EstimatedNav;
                fund.LatestEstimationTime = est.EstimatedTime;
                fund.LatestChangePct = est.EstimatedChangePct;
                updated++;
            }
            else if (navByCode.TryGetValue(fund.Code, out var navEst))
            {
                // 无盘中估值（QDII 等）→ 仅补漏净值
                if (navEst.LastNavDate > fund.LatestNavDate)
                {
                    fund.LatestNav = navEst.LastNav;
                    fund.LatestNavDate = navEst.LastNavDate;
                }
                // QDII 自算估值覆盖 0
                if (qdiiEstimates.TryGetValue(fund.Code, out var qdiiPct))
                {
                    fund.LatestChangePct = qdiiPct;
                    fund.LatestEstimation = null;
                    fund.LatestEstimationTime = DateTime.Now;
                    qdiiEstimated++;
                }
                else
                {
                    fund.LatestChangePct = 0;
                    fund.LatestEstimation = null;
                    fund.LatestEstimationTime = null;
                }
                fallback++;
            }
            else
            {
                fund.LatestChangePct = 0;
            }
        }

        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Estimation sync complete: {Updated} estimated, {Fallback} nav-fallback ({Qdii} qdii-estimated), {Total} total",
            updated, fallback, qdiiEstimated, funds.Count);
    }

    public async Task SyncDailyNavAsync(CancellationToken ct = default)
    {
        var funds = await _db.Funds.ToListAsync(ct);
        var today = DateTime.Today;
        _logger.LogInformation("Syncing daily NAV for {Count} funds", funds.Count);

        // 批量获取（2 次请求覆盖全部基金），替代逐条 pingzhongdata + 200ms 延迟
        var batchNavs = await _client.GetBatchEstimationsAsync(funds.Select(f => f.Code).ToList(), ct);
        var navByCode = batchNavs.ToDictionary(e => e.FundCode);

        foreach (var fund in funds)
        {
            if (!navByCode.TryGetValue(fund.Code, out var est)) continue;

            // 有更新的净值就写入（项目不常运行时补漏）
            if (est.LastNavDate > fund.LatestNavDate)
            {
                // 昨日涨幅 = 新净值日之前最近一个净值日的涨跌幅
                fund.PreviousChangePct = await _db.NavHistories.AsNoTracking()
                    .Where(n => n.FundCode == fund.Code && n.Date < est.LastNavDate)
                    .OrderByDescending(n => n.Date)
                    .Select(n => n.ChangePct)
                    .FirstOrDefaultAsync(ct);

                var existing = await _db.NavHistories.FindAsync(new object?[] { fund.Code, est.LastNavDate }, ct);
                if (existing == null)
                {
                    _db.NavHistories.Add(new NavHistory
                    {
                        FundCode = fund.Code,
                        Date = est.LastNavDate,
                        UnitNav = est.LastNav,
                        CumulativeNav = null,
                        ChangePct = est.EstimatedChangePct,
                    });
                }

                fund.LatestNav = est.LastNav;
                fund.LatestNavDate = est.LastNavDate;
            }

            // 仅当净值日期为今天（收盘后）时覆盖估值，避免盘中清掉实时估值
            if (est.LastNavDate == today)
            {
                fund.LatestChangePct = est.EstimatedChangePct;
                fund.LatestEstimation = null;
                fund.LatestEstimationTime = null;
            }
        }

        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Daily NAV sync complete");
    }

    public async Task BackfillHistoryAsync(string fundCode, DateTime startDate, DateTime endDate, CancellationToken ct = default)
    {
        _logger.LogInformation("Backfilling history for {Code} from {Start} to {End}", fundCode, startDate, endDate);

        var history = await _client.GetHistoryAsync(fundCode, startDate, endDate, ct);
        _logger.LogInformation("Fetched {Count} NAV records for {Code}", history.Count, fundCode);

        foreach (var item in history)
        {
            var existing = await _db.NavHistories.FindAsync(new object?[] { fundCode, item.Date }, ct);
            if (existing == null)
            {
                _db.NavHistories.Add(new NavHistory
                {
                    FundCode = fundCode,
                    Date = item.Date,
                    UnitNav = item.UnitNav,
                    CumulativeNav = item.CumulativeNav,
                    ChangePct = item.ChangePct,
                });
            }
        }

        var fund = await _db.Funds.FirstOrDefaultAsync(f => f.Code == fundCode, ct);
        if (fund != null && history.Count > 0)
        {
            var latest = history.OrderByDescending(x => x.Date).First();
            fund.LatestNav = latest.UnitNav;
            fund.LatestNavDate = latest.Date;
        }

        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Backfill complete for {Code}", fundCode);
    }
}
