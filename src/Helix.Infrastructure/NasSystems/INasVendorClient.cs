using Helix.Application.Abstractions.NasSystems;

namespace Helix.Infrastructure.NasSystems;

internal interface INasVendorClient
{
    Task<NasProbe> ProbeAsync(string host, CancellationToken cancellationToken);

    Task<Result<NasSystemStatus>> GetStatusAsync(NasEndpoint endpoint, CancellationToken cancellationToken);

    Task<Result> PowerAsync(NasEndpoint endpoint, NasPowerAction action, CancellationToken cancellationToken);

    void Forget(Guid nasSystemId);
}
