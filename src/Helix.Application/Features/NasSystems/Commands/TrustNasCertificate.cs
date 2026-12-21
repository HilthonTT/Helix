using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Connector;
using Helix.Application.Abstractions.Data;
using Helix.Application.Abstractions.Handlers;
using Helix.Application.Core.Errors;
using Helix.Application.Core.NasSystems;
using Helix.Domain.Drives;
using Helix.Domain.NasSystems;
using Helix.Domain.Users;
using Microsoft.Extensions.Logging;

namespace Helix.Application.Features.NasSystems.Commands;

public sealed class TrustNasCertificate(
    INasSystemRepository nasSystemRepository,
    IDriveRepository driveRepository,
    IDriveRouter driveRouter,
    IUnitOfWork unitOfWork,
    ILoggedInUser loggedInUser,
    ILogger<TrustNasCertificate> logger) : IHandler
{
    public sealed record Request(Guid NasSystemId, string Fingerprint);

    public async Task<Result> Handle(Request request, CancellationToken cancellationToken = default)
    {
        if (request.NasSystemId == Guid.Empty || string.IsNullOrWhiteSpace(request.Fingerprint))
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

        system.TrustCertificate(address, system.Port, request.Fingerprint);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        logger.LogInformation("The user trusted a new certificate for a {Vendor} NAS.", system.Vendor);

        return Result.Success();
    }
}
