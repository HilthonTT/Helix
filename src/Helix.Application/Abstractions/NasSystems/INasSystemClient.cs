namespace Helix.Application.Abstractions.NasSystems;

public interface INasSystemClient
{
    Task<NasDetection?> DetectAsync(string host, bool force, CancellationToken cancellationToken = default);

    Task<Result<NasSystemStatus>> GetStatusAsync(NasEndpoint endpoint, CancellationToken cancellationToken = default);

    Task<Result> PowerAsync(NasEndpoint endpoint, NasPowerAction action, CancellationToken cancellationToken = default);

    void Forget(Guid nasSystemId);
}
