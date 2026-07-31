using PanMemory.Domain.Dtos;

namespace PanMemory.Domain.Services;

public interface IFundNavClient
{
    Task<EstimationDto?> GetEstimationAsync(string fundCode, CancellationToken ct = default);
    /// <summary>
    /// 批量获取基金净值+估值（天天基金 FundMNFInfo App API）。一次最多 50 只。
    /// EstimatedTime 有值=盘中估值，null=仅有收盘净值（QDII 等），EstimatedChangePct 取 NAVCHGRT。
    /// </summary>
    Task<List<EstimationDto>> GetBatchEstimationsAsync(IReadOnlyCollection<string> fundCodes, CancellationToken ct = default);
    Task<List<NavHistoryDto>> GetHistoryAsync(string fundCode, DateTime startDate, DateTime endDate, CancellationToken ct = default);
}
