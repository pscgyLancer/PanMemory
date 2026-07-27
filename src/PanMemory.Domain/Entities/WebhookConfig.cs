using PanMemory.Domain.Enums;

namespace PanMemory.Domain.Entities;

public class WebhookConfig
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string? Secret { get; set; }
    public WebhookPlatform Platform { get; set; }
    public bool Enabled { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
