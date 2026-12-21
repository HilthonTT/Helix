using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Connector;
using Helix.Application.Abstractions.Data;
using Helix.Application.Abstractions.Handlers;
using Helix.Application.Abstractions.NasSystems;
using Helix.Application.Core.Errors;
using Helix.Application.Core.NasSystems;
using Helix.Application.Features.NasSystems.Contracts;
using Helix.Domain.Drives;
using Helix.Domain.NasSystems;
using Helix.Domain.Users;

namespace Helix.Application.Features.NasSystems.Queries;

public sealed class GetNasSystemStatus(
    INasSystemRepository nasSystemRepository,
    IDriveRepository driveRepository,
    IDriveRouter driveRouter,
    IUnitOfWork unitOfWork,
    ILoggedInUser loggedInUser,
    INasSystemClient nasSystemClient,
    IDateTimeProvider dateTimeProvider) : IHandler
{
    public sealed record Request(Guid NasSystemId);

    public async Task<Result<NasSystemReport>> Handle(Request request, CancellationToken cancellationToken = default)
    {
        if (request.NasSystemId == Guid.Empty)
        {
            return Result.Failure<NasSystemReport>(ValidationErrors.MissingFields);
        }

        if (!loggedInUser.IsLoggedIn)
        {
            return Result.Failure<NasSystemReport>(AuthenticationErrors.InvalidPermissions);
        }

        NasSystem? system = await nasSystemRepository.GetByIdAsync(request.NasSystemId, cancellationToken);
        if (system is null)
        {
            return Result.Failure<NasSystemReport>(NasSystemErrors.NotFound(request.NasSystemId));
        }

        if (system.UserId != loggedInUser.UserId)
        {
            return Result.Failure<NasSystemReport>(AuthenticationErrors.InvalidPermissions);
        }

        List<Drive> drives = await driveRepository.GetAsNoTrackingAsync(loggedInUser.UserId, cancellationToken);

        string address = await NasRouting.AddressAsync(system.Host, drives, driveRouter, cancellationToken);

        NasEndpoint endpoint = NasCredentials.EndpointFor(system, drives, address);

        Result<NasSystemStatus> status = await nasSystemClient.GetStatusAsync(endpoint, cancellationToken);
        if (status.IsFailure)
        {
            return Result.Failure<NasSystemReport>(status.Error);
        }

        if (NasCertificateTrust.Record(system, endpoint, nasSystemClient))
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return new NasSystemReport(
            system.Id,
            system.Name,
            system.Vendor,
            status.Value,
            NasHealth.Evaluate(status.Value),
            dateTimeProvider.UtcNow);
    }
}
