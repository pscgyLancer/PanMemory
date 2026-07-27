using PanMemory.Domain.Entities;

namespace PanMemory.Domain.Services;

public interface IAlertEngine
{
    Task CheckAllAsync(CancellationToken ct = default);
    Task<List<Alert>> GetUnreadAlertsAsync();
    Task MarkAsReadAsync(long alertId);
}
