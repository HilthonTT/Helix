using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Data;
using Helix.Application.Abstractions.Handlers;
using Helix.Application.Core.Errors;
using Helix.Domain.SyncJobs;
using Helix.Domain.Users;

namespace Helix.Application.Features.SyncJobs.Commands;

public sealed class DeleteSyncJob(
    ISyncJobRepository syncJobRepository,
    IUnitOfWork unitOfWork,
    ILoggedInUser loggedInUser) : IHandler
{
    public sealed record Request(Guid SyncJobId);

    public async Task<Result> Handle(Request request, CancellationToken cancellationToken = default)
    {
        if (request.SyncJobId == Guid.Empty)
        {
            return Result.Failure(ValidationErrors.MissingFields);
        }

        if (!loggedInUser.IsLoggedIn)
        {
            return Result.Failure(AuthenticationErrors.InvalidPermissions);
        }

        SyncJob? job = await syncJobRepository.GetByIdAsync(request.SyncJobId, cancellationToken);
        if (job is null)
        {
            return Result.Failure(SyncJobErrors.NotFound(request.SyncJobId));
        }

        if (job.UserId != loggedInUser.UserId)
        {
            return Result.Failure(AuthenticationErrors.InvalidPermissions);
        }

        syncJobRepository.Remove(job);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
