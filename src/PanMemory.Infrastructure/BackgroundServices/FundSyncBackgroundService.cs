using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PanMemory.Domain.Services;
using PanMemory.Infrastructure.Services;

namespace PanMemory.Infrastructure.BackgroundServices;

/// <summary>
/// 工作日 9:30 / 11:30 / 14:30 抓实时估值，15:30 抓当日净值。
/// 每分钟轮询当前时间，命中触发时点窗口（5 分钟内）且当日未触发过则执行一次。
/// </summary>
public class FundSyncBackgroundService : BackgroundService
{
    // 调度时点：9:30, 11:30, 14:30, 15:30（仅工作日）
    private static readonly int[] SyncHours = { 9, 11, 14, 15 };
    private static readonly int[] SyncMinutes = { 30, 30, 30, 30 };

    private readonly IServiceProvider _sp;
    private readonly IWorkdayCalendar _calendar;
    private readonly ILogger<FundSyncBackgroundService> _logger;

    private int _lastTriggeredDate = -1;
    private readonly HashSet<int> _triggeredToday = new();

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
                    _triggeredToday.Clear();
                    _lastTriggeredDate = now.DayOfYear;
                }

                if (_calendar.IsWorkday(now))
                {
                    for (int i = 0; i < SyncHours.Length; i++)
                    {
                        if (_triggeredToday.Contains(i)) continue;

                        var triggerTime = new DateTime(now.Year, now.Month, now.Day,
                            SyncHours[i], SyncMinutes[i], 0);

                        if (now >= triggerTime && now < triggerTime.AddMinutes(5))
                        {
                            using var scope = _sp.CreateScope();
                            var syncSvc = scope.ServiceProvider.GetRequiredService<IFundSyncService>();

                            // 15:30 调用 SyncDailyNavAsync，其他调用 SyncEstimationAsync
                            if (SyncHours[i] == 15)
                            {
                                await syncSvc.SyncDailyNavAsync(stoppingToken);
                            }
                            else
                            {
                                await syncSvc.SyncEstimationAsync(stoppingToken);
                            }

                            _triggeredToday.Add(i);
                            _logger.LogInformation("FundSync triggered at {Time} (slot {Slot})", triggerTime, i);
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
