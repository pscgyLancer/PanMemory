using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PanMemory.Domain.Services;
using PanMemory.Infrastructure.Services;

namespace PanMemory.Infrastructure.BackgroundServices;

/// <summary>
/// 工作日盘中每 30 分钟同步估值（新浪）；收盘后 19:00–21:00 每 30 分钟同步净值（东财，
/// 覆盖不同基金陆续发布的时间差，幂等设计）。
/// </summary>
public class FundSyncBackgroundService : BackgroundService
{
    // 盘中估值窗口：09:30–16:30（新浪收盘后 16:04 左右还有尾盘修正数据）
    private static readonly TimeSpan EstimationWindowStart = new(9, 30, 0);
    private static readonly TimeSpan EstimationWindowEnd = new(16, 30, 0);
    private static readonly TimeSpan EstimationInterval = TimeSpan.FromMinutes(30);

    // 收盘净值窗口：18:00–24:00（基金净值陆续发布，多跑几轮兜底）
    private static readonly TimeSpan NavWindowStart = new(18, 0, 0);
    private static readonly TimeSpan NavWindowEnd = new(24, 0, 0);
    private static readonly TimeSpan NavInterval = TimeSpan.FromMinutes(30);

    private readonly IServiceProvider _sp;
    private readonly IWorkdayCalendar _calendar;
    private readonly ILogger<FundSyncBackgroundService> _logger;

    private int _lastTriggeredDate = -1;
    private DateTime _lastEstimationAt = DateTime.MinValue;
    private DateTime _lastNavAt = DateTime.MinValue;

    public FundSyncBackgroundService(IServiceProvider sp,
        IWorkdayCalendar calendar,
        ILogger<FundSyncBackgroundService> logger)
    {
        _sp = sp;
        _calendar = calendar;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("FundSyncBackgroundService started");

        // 启动时立即同步一次，项目不常运行时确保数据新鲜
        try
        {
            using var scope = _sp.CreateScope();
            var syncSvc = scope.ServiceProvider.GetRequiredService<IFundSyncService>();
            // 先补漏净值（latestNav 可能停留在多日前），再同步今日估值
            await syncSvc.SyncDailyNavAsync(stoppingToken);
            await syncSvc.SyncEstimationAsync(stoppingToken);
            _lastEstimationAt = DateTime.Now;
            _logger.LogInformation("Startup sync complete");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Startup sync failed, will retry next cycle");
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            var now = DateTime.Now;
            try
            {
                // 每日清零
                if (now.DayOfYear != _lastTriggeredDate)
                {
                    _lastEstimationAt = DateTime.MinValue;
                    _lastNavAt = DateTime.MinValue;
                    _lastTriggeredDate = now.DayOfYear;
                }

                if (_calendar.IsWorkday(now))
                {
                    // 盘中估值：交易窗口内每 30 分钟一次
                    if (now.TimeOfDay >= EstimationWindowStart && now.TimeOfDay <= EstimationWindowEnd
                        && now - _lastEstimationAt >= EstimationInterval)
                    {
                        using var scope = _sp.CreateScope();
                        var syncSvc = scope.ServiceProvider.GetRequiredService<IFundSyncService>();
                        await syncSvc.SyncEstimationAsync(stoppingToken);
                        _lastEstimationAt = now;
                    }

                    // 收盘净值：19:00–21:00 每 30 分钟一次，覆盖不同基金陆续发布的时间差
                    if (now.TimeOfDay >= NavWindowStart && now.TimeOfDay <= NavWindowEnd
                        && now - _lastNavAt >= NavInterval)
                    {
                        using var scope = _sp.CreateScope();
                        var syncSvc = scope.ServiceProvider.GetRequiredService<IFundSyncService>();
                        await syncSvc.SyncDailyNavAsync(stoppingToken);
                        _lastNavAt = now;
                        _logger.LogInformation("NAV sync cycle completed at {Time}", now.TimeOfDay);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "FundSyncBackgroundService error");
            }

            // 每分钟检查一次
            try
            {
                await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        _logger.LogInformation("FundSyncBackgroundService stopped");
    }
}
