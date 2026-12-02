using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Data;
using Helix.Application.Abstractions.Files;
using Helix.Application.Abstractions.Handlers;
using Helix.Application.Core.Files;
using Helix.Domain.SyncJobs;
using Helix.Domain.Users;

namespace Helix.Application.Features.SyncJobs.Commands;

public sealed class CreateSyncJob(
    ISyncJobRepository syncJobRepository,
    IUnitOfWork unitOfWork,
    ILoggedInUser loggedInUser,
    IFileStore fileStore) : IHandler
{
    public sealed record Request(
        string Name,
        string SourcePath,
        string DestinationPath,
        SyncMode Mode,
        FileComparison Comparison);

    public async Task<Result<SyncJob>> Handle(Request request, CancellationToken cancellationToken = default)
    {
        Result<(string Source, string Destination)> validation = Validate(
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

        if (!await syncJobRepository.IsNameUniqueAsync(loggedInUser.UserId, request.Name.Trim(), null, cancellationToken))
        {
            return Result.Failure<SyncJob>(SyncJobErrors.NameNotUnique);
        }

        var job = SyncJob.Create(
            loggedInUser.UserId,
            request.Name,
            validation.Value.Source,
            validation.Value.Destination,
            request.Mode,
            request.Comparison);

        syncJobRepository.Insert(job);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return job;
    }

    internal static Result<(string Source, string Destination)> Validate(
        IFileStore fileStore,
        string? name,
        string? sourcePath,
        string? destinationPath,
        SyncMode mode,
        FileComparison comparison)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > SyncJob.MaximumNameLength)
        {
            return Result.Failure<(string, string)>(SyncJobErrors.NameRequired);
        }

        if (!Enum.IsDefined(mode))
        {
            return Result.Failure<(string, string)>(SyncJobErrors.UnknownMode);
        }

        if (!Enum.IsDefined(comparison))
        {
            return Result.Failure<(string, string)>(SyncJobErrors.UnknownComparison);
        }

        return FilePairs.Validate(fileStore, sourcePath, destinationPath);
    }
}
