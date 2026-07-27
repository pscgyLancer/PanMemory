using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PanMemory.Domain.Services;
using PanMemory.Infrastructure.Services;

namespace PanMemory.Infrastructure.BackgroundServices;

/// <summary>
/// 工作日 19:00 抓收盘净值（fundgz 实时估值接口已于 2026-07-21 下线，盘中估值调度移除）。
/// 每分钟轮询当前时间，命中触发时点窗口（5 分钟内）且当日未触发过则执行一次。
/// </summary>
public class FundSyncBackgroundService : BackgroundService
{
    private const int TriggerHour = 19;
    private const int TriggerMinute = 0;

    private readonly IServiceProvider _sp;
    private readonly IWorkdayCalendar _calendar;
    private readonly ILogger<FundSyncBackgroundService> _logger;

    private int _lastTriggeredDate = -1;
    private bool _triggered;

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

                if (_calendar.IsWorkday(now) && !_triggered)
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
