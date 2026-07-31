namespace PanMemory.Domain.Services;

public interface IQdiiEstimationService
{
    /// <summary>
    /// 批量估算 QDII 基金涨跌幅。返回 fundCode → estimatedChangePct。
    /// 仅含成功估算的基金；持仓为空或行情获取失败的基金不包含在结果中。
    /// </summary>
    Task<Dictionary<string, decimal>> EstimateBatchAsync(IReadOnlyCollection<string> fundCodes, CancellationToken ct = default);
}
