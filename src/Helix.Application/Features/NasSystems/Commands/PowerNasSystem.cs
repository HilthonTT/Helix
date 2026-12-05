using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Connector;
using Helix.Application.Abstractions.Handlers;
using Helix.Application.Abstractions.NasSystems;
using Helix.Application.Core.Errors;
using Helix.Application.Core.NasSystems;
using Helix.Domain.Drives;
using Helix.Domain.NasSystems;
using Helix.Domain.Users;
using Microsoft.Extensions.Logging;

namespace Helix.Application.Features.NasSystems.Commands;

public sealed class PowerNasSystem(
    INasSystemRepository nasSystemRepository,
    IDriveRepository driveRepository,
    IDriveRouter driveRouter,
    ILoggedInUser loggedInUser,
    INasSystemClient nasSystemClient,
    ILogger<PowerNasSystem> logger) : IHandler
{
    public sealed record Request(Guid NasSystemId, NasPowerAction Action);

    public async Task<Result> Handle(Request request, CancellationToken cancellationToken = default)
    {
        if (request.NasSystemId == Guid.Empty || !Enum.IsDefined(request.Action))
        {
            return Result.Failure(ValidationErrors.MissingFields);
        }

        if (!loggedInUser.IsLoggedIn)
        {
            return Result.Failure(AuthenticationErrors.InvalidPermissions);
        }

        NasSystem? system = await nasSystemRepository.GetByIdAsync(request.NasSystemId, cancellationToken);
        if (system is null)
        {
            return Result.Failure(NasSystemErrors.NotFound(request.NasSystemId));
        }

        if (system.UserId != loggedInUser.UserId)
        {
            return Result.Failure(AuthenticationErrors.InvalidPermissions);
        }

        List<Drive> drives = await driveRepository.GetAsNoTrackingAsync(loggedInUser.UserId, cancellationToken);

        string address = await NasRouting.AddressAsync(system.Host, drives, driveRouter, cancellationToken);

        Result result = await nasSystemClient.PowerAsync(NasCredentials.EndpointFor(system, drives, address), request.Action, cancellationToken);

        if (result.IsSuccess)
        {
            logger.LogInformation("Asked a {Vendor} NAS to {Action}.", system.Vendor, request.Action);
        }
        else
        {
            logger.LogWarning("A {Vendor} NAS did not accept {Action}: {Reason}", system.Vendor, request.Action, result.Error.Code);
        }

        return result;
    }
}
