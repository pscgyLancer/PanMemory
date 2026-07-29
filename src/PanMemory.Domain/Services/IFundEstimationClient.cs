using PanMemory.Domain.Dtos;

namespace PanMemory.Domain.Services;

/// <summary>
/// 盘中估值客户端（批量）。与 IFundNavClient 分离：估值源是灰色第三方接口，随时可能失效换源。
/// </summary>
public interface IFundEstimationClient
{
    Task<List<EstimationDto>> GetEstimationsAsync(IReadOnlyCollection<string> fundCodes, CancellationToken ct = default);
}
