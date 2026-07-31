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
    private readonly ILogger<FundSyncService> _logger;

    public FundSyncService(PanMemoryDbContext db, IFundNavClient client,
        IFundEstimationClient estimationClient, ILogger<FundSyncService> logger)
    {
        _db = db;
        _client = client;
        _estimationClient = estimationClient;
        _logger = logger;
    }

    public async Task SyncEstimationAsync(CancellationToken ct = default)
    {
        var funds = await _db.Funds.ToListAsync(ct);
        _logger.LogInformation("Syncing estimation for {Count} funds", funds.Count);

        var estimations = await _estimationClient.GetEstimationsAsync(funds.Select(f => f.Code).ToList(), ct);
        // 只采用今日估值；QDII/停更基金返回旧日期，保留原值（东财净值同步会覆盖）
        var today = DateTime.Today;
        var byCode = estimations
            .Where(e => e.EstimatedTime?.Date == today)
            .ToDictionary(e => e.FundCode);

        var updated = 0;
        var fallback = 0;
        foreach (var fund in funds)
        {
            if (byCode.TryGetValue(fund.Code, out var est))
            {
                fund.LatestEstimation = est.EstimatedNav;
                fund.LatestEstimationTime = est.EstimatedTime;
                fund.LatestChangePct = est.EstimatedChangePct;
                updated++;
            }
            else
            {
                // 新浪未返回今日估值（QDII、停更基金等）
                // 先清零今日涨跌，避免上次旧值残留误导
                fund.LatestChangePct = 0;
                // ponytail: 逐条调用东财 pingzhongdata，每条 ~100ms，24 条约 2s，30 分钟轮询间隔可接受
                try
                {
                    var navEst = await _client.GetEstimationAsync(fund.Code, ct);
                    if (navEst != null)
                    {
                        // 补漏净值（启动时 SyncDailyNavAsync 可能已更新，但定时轮询时此处是唯一路径）
                        if (navEst.LastNavDate > fund.LatestNavDate)
                        {
                            fund.LatestNav = navEst.LastNav;
                            fund.LatestNavDate = navEst.LastNavDate;
                        }
                        // 仅当净值日期=今天（收盘后）才更新涨跌，旧日期的涨跌不代表今日
                        if (navEst.LastNavDate == today && navEst.EstimatedChangePct != null)
                        {
                            fund.LatestChangePct = navEst.EstimatedChangePct;
                        }
                        fallback++;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Estimation fallback failed for {Code}", fund.Code);
                }
                await Task.Delay(200, ct);
            }
        }

        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Estimation sync complete: {Updated}/{Total} updated ({Fallback} via fallback)", updated + fallback, funds.Count, fallback);
    }

    public async Task SyncDailyNavAsync(CancellationToken ct = default)
    {
        var funds = await _db.Funds.ToListAsync(ct);
        var today = DateTime.Today;
        _logger.LogInformation("Syncing daily NAV for {Count} funds", funds.Count);

        foreach (var fund in funds)
        {
            try
            {
                var est = await _client.GetEstimationAsync(fund.Code, ct);
                if (est == null) continue;

                // 有更新的净值就写入（项目不常运行时补漏）
                if (est.LastNavDate > fund.LatestNavDate)
                {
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
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to sync daily NAV for {Code}", fund.Code);
            }
            // ponytail: 东财 pingzhongdata 限速 514，逐条间隔 200ms 避免触发
            await Task.Delay(200, ct);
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
