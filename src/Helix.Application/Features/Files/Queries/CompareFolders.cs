using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Files;
using Helix.Application.Abstractions.Handlers;
using Helix.Application.Core.Errors;
using Helix.Application.Core.Files;
using Helix.Application.Features.Files.Contracts;
using Helix.Domain.SyncJobs;
using Helix.Domain.Users;

namespace Helix.Application.Features.Files.Queries;

public sealed class CompareFolders(IFileStore fileStore, ILoggedInUser loggedInUser) : IHandler
{
    public sealed record Request(string Source, string Destination, FileComparison Comparison);

    public async Task<Result<FolderComparison>> Handle(
        Request request,
        IProgress<FileProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        Result<(string Source, string Destination)> paths = FilePairs.Validate(
            fileStore,
            request.Source,
            request.Destination);

        if (paths.IsFailure)
        {
            return Result.Failure<FolderComparison>(paths.Error);
        }

        if (!Enum.IsDefined(request.Comparison))
        {
            return Result.Failure<FolderComparison>(SyncJobErrors.UnknownComparison);
        }

        if (!loggedInUser.IsLoggedIn)
        {
            return Result.Failure<FolderComparison>(AuthenticationErrors.InvalidPermissions);
        }

        (string source, string destination) = paths.Value;

        if (!fileStore.DirectoryExists(source))
        {
            return Result.Failure<FolderComparison>(FileErrors.SourceUnavailable);
        }

        if (!fileStore.DirectoryExists(destination))
        {
            return Result.Failure<FolderComparison>(FileErrors.FolderUnavailable);
        }

        try
        {
            progress?.Report(new FileProgress(FilePhase.Scanning, 0, 0, 0, 0));

            FileListing sourceFiles = fileStore.List(source, cancellationToken);
            FileListing destinationFiles = fileStore.List(destination, cancellationToken);

            return await FolderDiff.CompareAsync(
                fileStore,
                source,
                sourceFiles,
                destination,
                destinationFiles,
                request.Comparison,
                progress,
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return Result.Failure<FolderComparison>(FileErrors.Cancelled);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Result.Failure<FolderComparison>(FileErrors.FolderUnavailable);
        }
    }
}
