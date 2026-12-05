using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Handlers;
using Helix.Domain.NasSystems;
using Helix.Domain.Users;

namespace Helix.Application.Features.NasSystems.Queries;

public sealed class GetNasSystems(
    INasSystemRepository nasSystemRepository,
    ILoggedInUser loggedInUser) : IHandler
{
    public async Task<Result<List<NasSystem>>> Handle(CancellationToken cancellationToken = default)
    {
        if (!loggedInUser.IsLoggedIn)
        {
            return Result.Failure<List<NasSystem>>(AuthenticationErrors.InvalidPermissions);
        }

        List<NasSystem> systems = await nasSystemRepository.GetAsNoTrackingAsync(loggedInUser.UserId, cancellationToken);

        return systems
            .OrderBy(system => system.Host, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
