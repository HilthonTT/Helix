using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Connector;
using Helix.Application.Abstractions.Data;
using Helix.Application.Abstractions.Files;
using Helix.Application.Abstractions.Handlers;
using Helix.Application.Core.Errors;
using Helix.Application.Core.Files;
using Helix.Application.Features.Files.Contracts;
using Helix.Application.Features.SyncJobs.Contracts;
using Helix.Domain.Drives;
using Helix.Domain.SyncJobs;
using Helix.Domain.Users;
using Microsoft.Extensions.Logging;

namespace Helix.Application.Features.SyncJobs.Commands;

public sealed class RunSyncJob(
    ISyncJobRepository syncJobRepository,
    IDriveRepository driveRepository,
    INasConnector nasConnector,
    IUnitOfWork unitOfWork,
    ILoggedInUser loggedInUser,
    IFileStore fileStore,
    IDateTimeProvider dateTimeProvider,
    ILogger<RunSyncJob> logger) : IHandler
{
    public sealed record Request(
        Guid SyncJobId,
        bool DryRun = false,
        bool Unattended = false,
        bool DeletionsOnly = false,
        IReadOnlyCollection<string>? ApprovedDeletions = null);

    public async Task<Result<SyncJobRun>> Handle(
        Request request,
        IProgress<FileProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!loggedInUser.IsLoggedIn)
        {
            return Result.Failure<SyncJobRun>(AuthenticationErrors.InvalidPermissions);
        }

        SyncJob? job = await syncJobRepository.GetByIdAsync(request.SyncJobId, cancellationToken);
        if (job is null)
        {
            return Result.Failure<SyncJobRun>(SyncJobErrors.NotFound(request.SyncJobId));
        }

        if (job.UserId != loggedInUser.UserId)
        {
            return Result.Failure<SyncJobRun>(AuthenticationErrors.InvalidPermissions);
        }

        if (request.DryRun)
        {
            return await RunAsync(job, request, progress, cancellationToken);
        }

        if (!SyncJobGate.TryEnter(job.Id))
        {
            return Result.Failure<SyncJobRun>(SyncJobErrors.AlreadyRunning);
        }

        try
        {
            return await RunAsync(job, request, progress, cancellationToken);
        }
        finally
        {
            SyncJobGate.Exit(job.Id);
        }
    }

    private async Task<Result<SyncJobRun>> RunAsync(
        SyncJob job,
        Request request,
        IProgress<FileProgress>? progress,
        CancellationToken cancellationToken)
    {
        Result<(string Source, string Destination)> paths = FilePairs.Validate(
            fileStore,
            job.SourcePath,
            job.DestinationPath);

        if (paths.IsFailure)
        {
            return Result.Failure<SyncJobRun>(paths.Error);
        }

        (string source, string destination) = paths.Value;

        List<Drive> drives = await driveRepository.GetAsNoTrackingAsync(loggedInUser.UserId, cancellationToken);

        if (!fileStore.DirectoryExists(source) ||
            DriveFolders.IsOnADisconnectedDrive(source, drives, nasConnector, fileStore.PathComparison))
        {
            return Result.Failure<SyncJobRun>(FileErrors.SourceUnavailable);
        }

        string destinationParent = Path.GetDirectoryName(destination) ?? destination;
        if ((!fileStore.DirectoryExists(destination) && !fileStore.DirectoryExists(destinationParent)) ||
            DriveFolders.IsOnADisconnectedDrive(destination, drives, nasConnector, fileStore.PathComparison))
        {
            return Result.Failure<SyncJobRun>(FileErrors.FolderUnavailable);
        }

        FolderComparison comparison;
        FileListing sourceFiles;

        try
        {
            progress?.Report(new FileProgress(FilePhase.Scanning, 0, 0, 0, 0));

            sourceFiles = fileStore.List(source, cancellationToken);

            FileListing destinationFiles = fileStore.DirectoryExists(destination)
                ? fileStore.List(destination, cancellationToken)
                : FileListing.Empty;

            if (job.Mirrors && sourceFiles.Files.Count == 0 && destinationFiles.Files.Count > 0)
            {
                return Result.Failure<SyncJobRun>(FileErrors.MirrorOfEmptySource);
            }

            comparison = await FolderDiff.CompareAsync(
                fileStore,
                source,
                sourceFiles,
                destination,
                destinationFiles,
                request is { DryRun: true, DeletionsOnly: true } ? FileComparison.SizeAndTime : job.Comparison,
                progress,
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return Result.Failure<SyncJobRun>(FileErrors.Cancelled);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Result.Failure<SyncJobRun>(FileErrors.FolderUnavailable);
        }

        List<FileDifference> copies = [.. comparison.OnlyInSource, .. comparison.Different];
        List<FileDifference> deletions = job.Mirrors ? [.. comparison.OnlyInDestination] : [];

        bool deletionsHeld = deletions.Count > 0 && comparison.SourceUnreadable > 0;
        if (deletionsHeld)
        {
            deletions = [];
        }

        int deletionsUnconfirmed = 0;
        if (request.ApprovedDeletions is not null)
        {
            HashSet<string> approved = new(request.ApprovedDeletions, StringComparer.FromComparison(fileStore.PathComparison));

            deletionsUnconfirmed = deletions.RemoveAll(deletion => !approved.Contains(deletion.RelativePath));
        }

        int deletionsLeft = 0;
        if (request.Unattended && deletions.Count > 0)
        {
            deletionsLeft = deletions.Count;
            deletions = [];
        }

        if (request.DryRun)
        {
            return new SyncJobRun(
                true,
                false,
                0,
                0,
                0,
                comparison.Identical,
                0,
                comparison.SourceUnreadable + comparison.DestinationUnreadable,
                deletionsHeld,
                [.. copies.Select(copy => copy.RelativePath)],
                [.. deletions.Select(deletion => deletion.RelativePath)],
                deletionsLeft);
        }

        if (copies.Count > 0)
        {
            try
            {
                fileStore.CreateDirectory(destination);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning("The destination folder could not be created: {ExceptionType}.", ex.GetType().Name);

                return Result.Failure<SyncJobRun>(FileErrors.FolderUnavailable);
            }
        }

        var outcome = new Outcome();
        bool deletionsHeldByFailures = false;

        try
        {
            await CopyAsync(source, destination, copies, outcome, progress, cancellationToken);

            if (outcome.Failed > 0 && deletions.Count > 0)
            {
                deletionsHeldByFailures = true;
                deletions = [];
            }

            Delete(source, destination, deletions, outcome, progress, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            outcome.Cancelled = true;
        }

        job.RecordRun(dateTimeProvider.UtcNow, outcome.Copied, outcome.Deleted, outcome.Failed);

        await unitOfWork.SaveChangesAsync(CancellationToken.None);

        logger.LogInformation(
            "Sync job ran: {Copied} copied, {Deleted} deleted, {Failed} failed, cancelled {Cancelled}, deletions held {Held}, left for a manual run {Left}.",
            outcome.Copied,
            outcome.Deleted,
            outcome.Failed,
            outcome.Cancelled,
            deletionsHeld || deletionsHeldByFailures,
            deletionsLeft);

        return new SyncJobRun(
            false,
            outcome.Cancelled,
            outcome.Copied,
            outcome.CopiedBytes,
            outcome.Deleted,
            comparison.Identical,
            outcome.Failed,
            comparison.SourceUnreadable + comparison.DestinationUnreadable,
            deletionsHeld,
            [.. copies.Select(copy => copy.RelativePath)],
            [.. deletions.Select(deletion => deletion.RelativePath)],
            deletionsLeft,
            deletionsHeldByFailures,
            deletionsUnconfirmed);
    }

    private async Task CopyAsync(
        string source,
        string destination,
        List<FileDifference> copies,
        Outcome outcome,
        IProgress<FileProgress>? progress,
        CancellationToken cancellationToken)
    {
        if (copies.Count == 0)
        {
            return;
        }

        long bytesTotal = copies.Sum(copy => copy.SourceLength ?? 0);
        int done = 0;

        foreach (FileDifference copy in copies)
        {
            cancellationToken.ThrowIfCancellationRequested();

            progress?.Report(new FileProgress(FilePhase.Copying, done, copies.Count, outcome.CopiedBytes, bytesTotal));

            try
            {
                await fileStore.CopyAsync(
                    Path.Combine(source, copy.RelativePath),
                    Path.Combine(destination, copy.RelativePath),
                    cancellationToken);

                outcome.Copied++;
                outcome.CopiedBytes += copy.SourceLength ?? 0;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning("Copying a file failed with {ExceptionType}.", ex.GetType().Name);

                outcome.Failed++;
            }

            done++;
        }
    }

    private void Delete(
        string source,
        string destination,
        List<FileDifference> deletions,
        Outcome outcome,
        IProgress<FileProgress>? progress,
        CancellationToken cancellationToken)
    {
        int done = 0;

        foreach (FileDifference deletion in deletions)
        {
            cancellationToken.ThrowIfCancellationRequested();

            progress?.Report(new FileProgress(FilePhase.Deleting, done, deletions.Count, 0, 0));

            try
            {
                fileStore.DeleteFile(Path.Combine(destination, deletion.RelativePath));

                outcome.Deleted++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning("Deleting a file failed with {ExceptionType}.", ex.GetType().Name);

                outcome.Failed++;
            }

            done++;
        }

        IEnumerable<string> folders = deletions
            .SelectMany(deletion => FolderPaths.ParentsOf(deletion.RelativePath))
            .Distinct(StringComparer.FromComparison(fileStore.PathComparison))
            .OrderByDescending(folder => folder.Length);

        foreach (string folder in folders)
        {
            if (fileStore.DirectoryExists(Path.Combine(source, folder)))
            {
                continue;
            }

            try
            {
                fileStore.TryRemoveEmptyDirectory(Path.Combine(destination, folder));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger.LogDebug("An emptied folder could not be removed: {ExceptionType}.", ex.GetType().Name);
            }
        }
    }

    private sealed class Outcome
    {
        public int Copied { get; set; }

        public long CopiedBytes { get; set; }

        public int Deleted { get; set; }

        public int Failed { get; set; }

        public bool Cancelled { get; set; }
    }
}
