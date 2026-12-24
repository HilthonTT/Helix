using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Connector;
using Helix.Application.Abstractions.Handlers;
using Helix.Application.Core.Errors;
using Helix.Application.Core.Validation;
using Helix.Domain.Drives;
using Helix.Domain.Users;

namespace Helix.Application.Features.Drives.Commands;

public sealed class TestDriveConnection(
    ILoggedInUser loggedInUser,
    INasConnector nasConnector) : IHandler
{
    public sealed record Request(
        string Letter,
        string Host,
        string Name,
        string Username,
        string Password,
        bool ConnectByHostname = false,
        string? RemoteHost = null,
        DriveProtocol Protocol = DriveProtocol.Smb,
        int? Port = null,
        string? HomeNetworkId = null);

    public async Task<Result> Handle(Request request, CancellationToken cancellationToken = default)
    {
        Result validationResult = Validate(request);
        if (validationResult.IsFailure)
        {
            return validationResult;
        }

        if (!loggedInUser.IsLoggedIn)
        {
            return Result.Failure(AuthenticationErrors.InvalidPermissions);
        }

        var candidate = Drive.Create(
            loggedInUser.UserId,
            request.Letter,
            request.Host,
            request.Name,
            request.Username,
            request.Password,
            connectByHostname: request.ConnectByHostname,
            protocol: request.Protocol,
            port: request.Port);

        candidate.ReachAwayAt(request.RemoteHost);

        candidate.PinToNetwork(request.HomeNetworkId, null);

        return await nasConnector.TestAsync(candidate, cancellationToken);
    }

    private static Result Validate(Request request)
    {
        if (!GeneralValidation.IsDriveLetter(request.Letter))
        {
            return Result.Failure(DriveErrors.NotALetter);
        }

        if (!GeneralValidation.IsValidHost(request.Host))
        {
            return Result.Failure(ValidationErrors.InvalidHost);
        }

        if (!string.IsNullOrWhiteSpace(request.RemoteHost) && !GeneralValidation.IsValidHost(request.RemoteHost))
        {
            return Result.Failure(DriveErrors.InvalidRemoteHost);
        }

        return ProtocolValidation.Validate(
            request.Protocol,
            request.Port,
            request.Letter,
            request.Host,
            request.Name,
            request.Username,
            request.Password);
    }
}
