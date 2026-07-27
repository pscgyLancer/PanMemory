using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PanMemory.Domain.Services;

namespace PanMemory.Infrastructure.BackgroundServices;

/// <summary>
/// 工作日 19:00 触发补仓止盈规则检查（依赖 15:30 完成的净值同步）。
/// </summary>
public class AlertCheckBackgroundService : BackgroundService
{
    private const int TriggerHour = 19;
    private const int TriggerMinute = 0;

    private readonly IServiceProvider _sp;
    private readonly IWorkdayCalendar _calendar;
    private readonly ILogger<AlertCheckBackgroundService> _logger;

    private int _lastTriggeredDate = -1;
    private bool _triggered;

    public AlertCheckBackgroundService(IServiceProvider sp,
        IWorkdayCalendar calendar,
        ILogger<AlertCheckBackgroundService> logger)
    {
        _sp = sp;
        _calendar = calendar;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("AlertCheckBackgroundService started");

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
                        var alertEngine = scope.ServiceProvider.GetRequiredService<IAlertEngine>();
                        await alertEngine.CheckAllAsync(stoppingToken);
                        _triggered = true;
                        _logger.LogInformation("AlertCheck triggered at {Time}", triggerTime);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AlertCheckBackgroundService error");
            }

            try
            {
                await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        _logger.LogInformation("AlertCheckBackgroundService stopped");
    }
}
