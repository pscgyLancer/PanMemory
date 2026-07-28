namespace PanMemory.Domain.Services;

public interface IAiService
{
    Task<string> ChatAsync(string userMessage, CancellationToken ct);
    Task<string> GetDailyAdviceAsync(CancellationToken ct);
    Task<string> GetDailyReviewAsync(CancellationToken ct);
}
