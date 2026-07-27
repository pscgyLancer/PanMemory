namespace PanMemory.Domain.Services;

public interface IHoldingDerivationService
{
    Task<HoldingView> DeriveAsync(long holdingId, CancellationToken ct = default);
    Task<List<HoldingView>> DeriveAllAsync(CancellationToken ct = default);
}
