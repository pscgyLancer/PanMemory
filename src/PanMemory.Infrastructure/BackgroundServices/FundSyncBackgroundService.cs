using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PanMemory.Domain.Services;
using PanMemory.Infrastructure.Services;

namespace PanMemory.Infrastructure.BackgroundServices;

/// <summary>
/// 工作日 19:00 抓收盘净值（东财）；交易时段每 30 分钟同步一次新浪盘中估值。
/// 每分钟轮询当前时间，命中触发时点窗口（5 分钟内）且当日未触发过则执行一次。
/// </summary>
public class FundSyncBackgroundService : BackgroundService
{
    private const int TriggerHour = 19;
    private const int TriggerMinute = 0;

    // 盘中估值窗口：09:30–16:30（新浪收盘后 16:04 左右还有尾盘修正数据）
    private static readonly TimeSpan EstimationWindowStart = new(9, 30, 0);
    private static readonly TimeSpan EstimationWindowEnd = new(16, 30, 0);
    private static readonly TimeSpan EstimationInterval = TimeSpan.FromMinutes(30);

    private readonly IServiceProvider _sp;
    private readonly IWorkdayCalendar _calendar;
    private readonly ILogger<FundSyncBackgroundService> _logger;

    private int _lastTriggeredDate = -1;
    private bool _triggered;
    private DateTime _lastEstimationAt = DateTime.MinValue;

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
                    _triggered = false;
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

                    // 收盘净值：19:00 每日一次
                    if (!_triggered)
                    {
                        var triggerTime = new DateTime(now.Year, now.Month, now.Day, TriggerHour, TriggerMinute, 0);
                        if (now >= triggerTime && now < triggerTime.AddMinutes(5))
                        {
                            using var scope = _sp.CreateScope();
                            var syncSvc = scope.ServiceProvider.GetRequiredService<IFundSyncService>();
                            await syncSvc.SyncDailyNavAsync(stoppingToken);
                            _triggered = true;
                            _logger.LogInformation("FundSync triggered at {Time}", triggerTime);
                        }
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
