using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Connector;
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

        NasSystemHealth[] health = await Task.WhenAll(systems
            .OrderBy(system => system.Host, StringComparer.OrdinalIgnoreCase)
            .Select(system => MeasureAsync(system, drives, cancellationToken)));

        return health.ToList();
    }

    private async Task<NasSystemHealth> MeasureAsync(NasSystem system, List<Drive> drives, CancellationToken cancellationToken)
    {
        string address = await NasRouting.AddressAsync(system.Host, drives, driveRouter, cancellationToken);

        Result<NasSystemStatus> status = await nasSystemClient.GetStatusAsync(NasCredentials.EndpointFor(system, drives, address), cancellationToken);

        return status.IsSuccess
            ? new NasSystemHealth(system.Id, system.Name, status.Value, null, NasHealth.Evaluate(status.Value))
            : new NasSystemHealth(system.Id, system.Name, null, status.Error, []);
    }
}
