using PanMemory.Domain.Dtos;

namespace PanMemory.Domain.Services;

public interface IAiService
{
    Task<string> ChatAsync(string userMessage, CancellationToken ct);
    Task<string> GetDailyAdviceAsync(CancellationToken ct);
    Task<string> GetDailyReviewAsync(CancellationToken ct);

    /// <summary>ADR-0014: 解析持仓截图，返回识别出的基金列表</summary>
    Task<List<ParsedHolding>> ParseHoldingsScreenshotAsync(byte[] imageBytes, string contentType, CancellationToken ct);
}
