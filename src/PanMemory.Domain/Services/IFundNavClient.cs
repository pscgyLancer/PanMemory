using PanMemory.Domain.Dtos;

namespace PanMemory.Domain.Services;

public interface IFundNavClient
{
    Task<EstimationDto?> GetEstimationAsync(string fundCode, CancellationToken ct = default);
    Task<List<NavHistoryDto>> GetHistoryAsync(string fundCode, DateTime startDate, DateTime endDate, CancellationToken ct = default);
}
