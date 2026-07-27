using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PanMemory.Domain.Dtos;
using PanMemory.Domain.Entities;
using PanMemory.Domain.Enums;
using PanMemory.Domain.Services;
using PanMemory.Infrastructure.Data;

namespace PanMemory.Infrastructure.Services;

public class AlertEngine : IAlertEngine
{
    private readonly PanMemoryDbContext _db;
    private readonly IHoldingDerivationService _derivation;
    private readonly IWebhookNotifier _notifier;
    private readonly ILogger<AlertEngine> _logger;

    public AlertEngine(PanMemoryDbContext db,
        IHoldingDerivationService derivation,
        IWebhookNotifier notifier,
        ILogger<AlertEngine> logger)
    {
        _db = db;
        _derivation = derivation;
        _notifier = notifier;
        _logger = logger;
    }

    public async Task CheckAllAsync(CancellationToken ct = default)
    {
        var holdingIds = await _db.Holdings.Select(h => h.Id).ToListAsync(ct);
        _logger.LogInformation("Checking alerts for {Count} holdings", holdingIds.Count);

        foreach (var id in holdingIds)
        {
            try
            {
                await CheckHoldingAsync(id, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to check holding {Id}", id);
            }
        }
    }

    private async Task CheckHoldingAsync(long holdingId, CancellationToken ct)
    {
        var view = await _derivation.DeriveAsync(holdingId, ct);
        if (view.BasePosition.Status == BasePositionStatus.InBand) return;

        var alertType = view.BasePosition.Status == BasePositionStatus.Topup
            ? AlertType.Topup
            : AlertType.Takeprofit;

        // 去重：同一 Holding 同方向 24h 内已有 Alert
        var since = DateTime.UtcNow.AddHours(-24);
        var exists = await _db.Alerts.AnyAsync(a =>
            a.HoldingId == holdingId && a.Type == alertType && a.CreatedAt >= since, ct);
        if (exists)
        {
            _logger.LogDebug("Alert already exists for holding {Id} type {Type} in last 24h", holdingId, alertType);
            return;
        }

        var alert = new Alert
        {
            HoldingId = holdingId,
            Type = alertType,
            CurrentValue = view.CurrentMarketValue,
            Threshold = alertType == AlertType.Topup
                ? view.BasePosition.LowerBound
                : view.BasePosition.UpperBound,
            DeviationPct = view.BasePosition.Target == 0
                ? 0
                : (view.CurrentMarketValue - view.BasePosition.Target) / view.BasePosition.Target * 100,
            CreatedAt = DateTime.UtcNow,
        };

        _db.Alerts.Add(alert);
        await _db.SaveChangesAsync(ct);

        // 推送 webhook
        var holding = await _db.Holdings.Include(h => h.Fund)
            .FirstOrDefaultAsync(h => h.Id == holdingId, ct);
        await _notifier.NotifyAsync(new WebhookPayload
        {
            FundName = holding?.Fund?.Name ?? "",
            FundCode = holding?.FundCode ?? "",
            Type = alertType.ToString().ToLower(),
            CurrentValue = alert.CurrentValue,
            Threshold = alert.Threshold,
            DeviationPct = alert.DeviationPct,
        }, ct);
    }

    public async Task<List<Alert>> GetUnreadAlertsAsync()
    {
        return await _db.Alerts
            .Where(a => a.ReadAt == null)
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync();
    }

    public async Task MarkAsReadAsync(long alertId)
    {
        var alert = await _db.Alerts.FirstOrDefaultAsync(a => a.Id == alertId);
        if (alert != null)
        {
            alert.ReadAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }
    }
}
