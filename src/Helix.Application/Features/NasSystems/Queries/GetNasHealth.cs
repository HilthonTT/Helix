using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Connector;
using Helix.Application.Abstractions.Data;
using Helix.Application.Abstractions.Handlers;
using Helix.Application.Abstractions.NasSystems;
using Helix.Application.Core.NasSystems;
using Helix.Application.Features.NasSystems.Contracts;
using Helix.Domain.Drives;
using Helix.Domain.NasSystems;
using Helix.Domain.Users;

namespace Helix.Application.Features.NasSystems.Queries;

public sealed class GetNasHealth(
    INasSystemRepository nasSystemRepository,
    IDriveRepository driveRepository,
    IDriveRouter driveRouter,
    IUnitOfWork unitOfWork,
    ILoggedInUser loggedInUser,
    INasSystemClient nasSystemClient) : IHandler
{
    public async Task<Result<List<NasSystemHealth>>> Handle(CancellationToken cancellationToken = default)
    {
        if (!loggedInUser.IsLoggedIn)
        {
            return Result.Failure<List<NasSystemHealth>>(AuthenticationErrors.InvalidPermissions);
        }

        List<NasSystem> systems = await nasSystemRepository.GetAsNoTrackingAsync(loggedInUser.UserId, cancellationToken);
        List<Drive> drives = await driveRepository.GetAsNoTrackingAsync(loggedInUser.UserId, cancellationToken);

        (NasSystemHealth Health, NasEndpoint Endpoint)[] measured = await Task.WhenAll(systems
            .OrderBy(system => system.Host, StringComparer.OrdinalIgnoreCase)
            .Select(system => MeasureAsync(system, drives, cancellationToken)));

        await RecordCertificatesAsync(measured, cancellationToken);

        return measured.Select(measurement => measurement.Health).ToList();
    }

    private async Task RecordCertificatesAsync(
        IEnumerable<(NasSystemHealth Health, NasEndpoint Endpoint)> measured,
        CancellationToken cancellationToken)
    {
        bool recorded = false;

        foreach ((NasSystemHealth health, NasEndpoint endpoint) in measured)
        {
            if (health.IsReachable &&
                NasCertificateTrust.Unrecorded(endpoint, nasSystemClient) is not null &&
                await nasSystemRepository.GetByIdAsync(endpoint.Id, cancellationToken) is NasSystem system)
            {
                recorded |= NasCertificateTrust.Record(system, endpoint, nasSystemClient);
            }
        }

        if (recorded)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task<(NasSystemHealth Health, NasEndpoint Endpoint)> MeasureAsync(NasSystem system, List<Drive> drives, CancellationToken cancellationToken)
    {
        string address = await NasRouting.AddressAsync(system.Host, drives, driveRouter, cancellationToken);

        NasEndpoint endpoint = NasCredentials.EndpointFor(system, drives, address);

        Result<NasSystemStatus> status = await nasSystemClient.GetStatusAsync(endpoint, cancellationToken);

        NasSystemHealth health = status.IsSuccess
            ? new NasSystemHealth(system.Id, system.Name, status.Value, null, NasHealth.Evaluate(status.Value))
            : new NasSystemHealth(system.Id, system.Name, null, status.Error, []);

        return (health, endpoint);
    }
}
