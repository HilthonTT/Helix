using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Data;
using Helix.Application.Abstractions.Handlers;
using Helix.Application.Abstractions.NasSystems;
using Helix.Application.Core.Errors;
using Helix.Domain.NasSystems;
using Helix.Domain.Users;

namespace Helix.Application.Features.NasSystems.Commands;

public sealed class UpdateNasSystem(
    INasSystemRepository nasSystemRepository,
    IUnitOfWork unitOfWork,
    ILoggedInUser loggedInUser,
    INasSystemClient nasSystemClient) : IHandler
{
    public sealed record Request(
        Guid NasSystemId,
        int? Port,
        bool UseHttps,
        bool UseDriveCredentials,
        string? Username,
        string? Password,
        bool AllowPlainHttp = false);

    public async Task<Result<NasSystem>> Handle(Request request, CancellationToken cancellationToken = default)
    {
        if (request.NasSystemId == Guid.Empty)
        {
            return Result.Failure<NasSystem>(ValidationErrors.MissingFields);
        }

        if (!loggedInUser.IsLoggedIn)
        {
            return Result.Failure<NasSystem>(AuthenticationErrors.InvalidPermissions);
        }

        NasSystem? system = await nasSystemRepository.GetByIdAsync(request.NasSystemId, cancellationToken);
        if (system is null)
        {
            return Result.Failure<NasSystem>(NasSystemErrors.NotFound(request.NasSystemId));
        }

        if (system.UserId != loggedInUser.UserId)
        {
            return Result.Failure<NasSystem>(AuthenticationErrors.InvalidPermissions);
        }

        int port = request.Port ?? system.Vendor.DefaultPort(request.UseHttps);
        if (!NasVendors.IsValidPort(port))
        {
            return Result.Failure<NasSystem>(NasSystemErrors.InvalidPort);
        }

        if (request.UseDriveCredentials)
        {
            system.UseDriveCredentials();
        }
        else
        {
            string? username = request.Username?.Trim();
            bool sameUser = string.Equals(username, system.Username, StringComparison.Ordinal);
            string? password = string.IsNullOrEmpty(request.Password) && sameUser && system.HasOwnCredentials
                ? system.Password
                : request.Password;

            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            {
                return Result.Failure<NasSystem>(NasSystemErrors.CredentialsRequired);
            }

            system.UseCredentials(username, password);
        }

        system.Reach(port, request.UseHttps, request.AllowPlainHttp);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        nasSystemClient.Forget(system.Id);

        return system;
    }
}
