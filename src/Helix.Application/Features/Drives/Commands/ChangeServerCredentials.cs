using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Connector;
using Helix.Application.Abstractions.Data;
using Helix.Application.Abstractions.Handlers;
using Helix.Application.Core.Drives;
using Helix.Application.Core.Errors;
using Helix.Application.Features.Drives.Contracts;
using Helix.Domain.Drives;
using Helix.Domain.NasSystems;
using Helix.Domain.Users;

namespace Helix.Application.Features.Drives.Commands;

public sealed class ChangeServerCredentials(
    IDriveRepository driveRepository,
    INasSystemRepository nasSystemRepository,
    IUnitOfWork unitOfWork,
    ILoggedInUser loggedInUser,
    INasConnector nasConnector) : IHandler
{
    public sealed record Request(Guid DriveId, string Username, string Password, bool SkipCheck = false);

    public async Task<Result<ServerCredentialChange>> Handle(Request request, CancellationToken cancellationToken = default)
    {
        if (request.DriveId == Guid.Empty ||
            string.IsNullOrWhiteSpace(request.Username) ||
            string.IsNullOrEmpty(request.Password))
        {
            return Result.Failure<ServerCredentialChange>(ValidationErrors.MissingFields);
        }

        if (!loggedInUser.IsLoggedIn)
        {
            return Result.Failure<ServerCredentialChange>(AuthenticationErrors.InvalidPermissions);
        }

        Drive? drive = await driveRepository.GetByIdAsync(request.DriveId, cancellationToken);
        if (drive is null)
        {
            return Result.Failure<ServerCredentialChange>(DriveErrors.NotFound(request.DriveId));
        }

        if (drive.UserId != loggedInUser.UserId)
        {
            return Result.Failure<ServerCredentialChange>(AuthenticationErrors.InvalidPermissions);
        }

        if (!drive.Protocol.UsesCredentials())
        {
            return Result.Failure<ServerCredentialChange>(DriveErrors.NoCredentials);
        }

        bool checkedOnServer = false;

        if (!request.SkipCheck)
        {
            bool joinsSession = nasConnector.IsLiveFrom(drive) || nasConnector.HasOtherMountsOn(drive);

            Result test = await TestAsync(drive, request, cancellationToken);

            if (test.IsSuccess)
            {
                checkedOnServer = !joinsSession;
            }
            else if (test.Error.Code != DriveErrors.SessionConflictCode)
            {
                return Result.Failure<ServerCredentialChange>(test.Error);
            }
        }

        string oldUsername = drive.Username;
        string oldPassword = drive.Password;

        List<Drive> drives = await driveRepository.GetAsync(loggedInUser.UserId, cancellationToken);
        IReadOnlyList<Drive> affected = ServerAccounts.SharingAccountWith(drive, drives);

        foreach (Drive sibling in affected)
        {
            sibling.ChangeCredentials(request.Username, request.Password);
        }

        int systemsUpdated = 0;

        List<NasSystem> systems = await nasSystemRepository.GetAsync(loggedInUser.UserId, cancellationToken);

        foreach (NasSystem system in systems.Where(system =>
            system.Serves(drive.Host) &&
            system.HasOwnCredentials &&
            string.Equals(system.Username, oldUsername, StringComparison.OrdinalIgnoreCase) &&
            system.Password == oldPassword))
        {
            system.UseCredentials(request.Username, request.Password);
            systemsUpdated++;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new ServerCredentialChange(
            [.. affected.Select(sibling => sibling.Id)],
            [.. affected.Select(sibling => sibling.Letter).Order(StringComparer.OrdinalIgnoreCase)],
            checkedOnServer,
            systemsUpdated);
    }

    private Task<Result> TestAsync(Drive drive, Request request, CancellationToken cancellationToken)
    {
        var candidate = Drive.Create(
            loggedInUser.UserId,
            drive.Letter,
            drive.Host,
            drive.Name,
            request.Username,
            request.Password,
            connectByHostname: drive.ConnectByHostname,
            protocol: drive.Protocol,
            port: drive.Port);

        candidate.ReachAwayAt(drive.RemoteHost);

        candidate.PinToNetwork(drive.HomeNetworkId, drive.HomeNetworkName);

        return nasConnector.TestAsync(candidate, cancellationToken);
    }
}
