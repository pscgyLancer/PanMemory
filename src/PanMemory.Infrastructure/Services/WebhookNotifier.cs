using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PanMemory.Domain.Dtos;
using PanMemory.Domain.Entities;
using PanMemory.Domain.Enums;
using PanMemory.Domain.Services;
using PanMemory.Infrastructure.Data;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace PanMemory.Infrastructure.Services;

public class WebhookNotifier : IWebhookNotifier
{
    private readonly PanMemoryDbContext _db;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<WebhookNotifier> _logger;

    public WebhookNotifier(PanMemoryDbContext db,
        IHttpClientFactory httpClientFactory,
        ILogger<WebhookNotifier> logger)
    {
        _db = db;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task NotifyAsync(WebhookPayload payload, CancellationToken ct = default)
    {
        var configs = await _db.WebhookConfigs.Where(c => c.Enabled).ToListAsync(ct);
        if (configs.Count == 0)
        {
            _logger.LogDebug("No enabled webhooks, skipping notification");
            return;
        }

        foreach (var config in configs)
        {
            try
            {
                await SendToPlatformAsync(config, payload, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to send webhook to {Url}", config.Url);
            }
        }
    }

    private async Task SendToPlatformAsync(WebhookConfig config, WebhookPayload payload, CancellationToken ct)
    {
        var client = _httpClientFactory.CreateClient("webhook");

        string json;
        switch (config.Platform)
        {
            case WebhookPlatform.Telegram:
                {
                    // Telegram bot API: 用户在 Url 字段填完整 API URL，Secret 存 chat_id
                    var text = $"🚀 {payload.FundName} ({payload.FundCode})\n" +
                               $"类型: {(payload.Type == "topup" ? "补仓提示" : "止盈提示")}\n" +
                               $"当前市值: {payload.CurrentValue:F2}\n" +
                               $"阈值: {payload.Threshold:F2}\n" +
                               $"偏离: {payload.DeviationPct:F2}%";
                    json = JsonSerializer.Serialize(new
                    {
                        chat_id = config.Secret,
                        text,
                        parse_mode = "Markdown"
                    });
                    break;
                }
            case WebhookPlatform.DingTalk:
                {
                    var text = BuildText(payload);
                    json = JsonSerializer.Serialize(new
                    {
                        msgtype = "text",
                        text = new { content = text }
                    });
                    break;
                }
            case WebhookPlatform.WeCom:
                {
                    var text = BuildText(payload);
                    json = JsonSerializer.Serialize(new
                    {
                        msgtype = "text",
                        text = new { content = text }
                    });
                    break;
                }
            case WebhookPlatform.Feishu:
                {
                    var text = BuildText(payload);
                    json = JsonSerializer.Serialize(new
                    {
                        msg_type = "text",
                        content = new { text }
                    });
                    break;
                }
            default:
                _logger.LogWarning("Unknown platform {Platform}", config.Platform);
                return;
        }

        var httpContent = new StringContent(json, Encoding.UTF8, "application/json");

        // 重试 3 次
        for (int i = 0; i < 3; i++)
        {
            try
            {
                var resp = await client.PostAsync(config.Url, httpContent, ct);
                if (resp.IsSuccessStatusCode) return;
                _logger.LogWarning("Webhook {Url} returned {Status}, attempt {Attempt}",
                    config.Url, resp.StatusCode, i + 1);
            }
            catch (TaskCanceledException) when (!ct.IsCancellationRequested)
            {
                _logger.LogWarning("Webhook {Url} timeout, attempt {Attempt}", config.Url, i + 1);
            }
            await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, i)), ct);
        }
        _logger.LogWarning("Webhook {Url} failed after 3 attempts", config.Url);
    }

    private static string BuildText(WebhookPayload payload)
    {
        return $"🚀 {payload.FundName} ({payload.FundCode})\n" +
               $"类型: {(payload.Type == "topup" ? "补仓提示" : "止盈提示")}\n" +
               $"当前市值: {payload.CurrentValue:F2}\n" +
               $"阈值: {payload.Threshold:F2}\n" +
               $"偏离: {payload.DeviationPct:F2}%";
    }
}
