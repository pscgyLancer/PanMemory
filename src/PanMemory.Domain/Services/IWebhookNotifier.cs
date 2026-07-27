using PanMemory.Domain.Dtos;

namespace PanMemory.Domain.Services;

public interface IWebhookNotifier
{
    Task NotifyAsync(WebhookPayload payload, CancellationToken ct = default);
}
