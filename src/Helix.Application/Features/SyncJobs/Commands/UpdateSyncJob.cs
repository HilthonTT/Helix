using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Data;
using Helix.Application.Abstractions.Files;
using Helix.Application.Abstractions.Handlers;
using Helix.Domain.SyncJobs;
using Helix.Domain.Users;

namespace Helix.Application.Features.SyncJobs.Commands;

public sealed class UpdateSyncJob(
    ISyncJobRepository syncJobRepository,
    IUnitOfWork unitOfWork,
    ILoggedInUser loggedInUser,
    IFileStore fileStore) : IHandler
{
    public sealed record Request(
        Guid SyncJobId,
        string Name,
        string SourcePath,
        string DestinationPath,
        SyncMode Mode,
        FileComparison Comparison);

    public async Task<Result<SyncJob>> Handle(Request request, CancellationToken cancellationToken = default)
    {
        Result<(string Source, string Destination)> validation = CreateSyncJob.Validate(
            fileStore,
            request.Name,
            request.SourcePath,
            request.DestinationPath,
            request.Mode,
            request.Comparison);

        if (validation.IsFailure)
        {
            return Result.Failure<SyncJob>(validation.Error);
        }

        if (!loggedInUser.IsLoggedIn)
        {
            return Result.Failure<SyncJob>(AuthenticationErrors.InvalidPermissions);
        }

        SyncJob? job = await syncJobRepository.GetByIdAsync(request.SyncJobId, cancellationToken);
        if (job is null)
        {
            return Result.Failure<SyncJob>(SyncJobErrors.NotFound(request.SyncJobId));
        }

        if (job.UserId != loggedInUser.UserId)
        {
            return Result.Failure<SyncJob>(AuthenticationErrors.InvalidPermissions);
        }

        if (!await syncJobRepository.IsNameUniqueAsync(loggedInUser.UserId, request.Name.Trim(), job.Id, cancellationToken))
        {
            return Result.Failure<SyncJob>(SyncJobErrors.NameNotUnique);
        }

        job.Update(
            request.Name,
            validation.Value.Source,
            validation.Value.Destination,
            request.Mode,
            request.Comparison);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return job;
    }
}
