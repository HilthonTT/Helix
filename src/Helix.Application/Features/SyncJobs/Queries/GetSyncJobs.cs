using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Handlers;
using Helix.Domain.SyncJobs;
using Helix.Domain.Users;

namespace Helix.Application.Features.SyncJobs.Queries;

public sealed class GetSyncJobs(
    ISyncJobRepository syncJobRepository,
    ILoggedInUser loggedInUser) : IHandler
{
    public async Task<Result<List<SyncJob>>> Handle(CancellationToken cancellationToken = default)
    {
        if (!loggedInUser.IsLoggedIn)
        {
            return Result.Failure<List<SyncJob>>(AuthenticationErrors.InvalidPermissions);
        }

        List<SyncJob> jobs = await syncJobRepository.GetAsNoTrackingAsync(loggedInUser.UserId, cancellationToken);

        return jobs
            .OrderBy(job => job.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }
}
