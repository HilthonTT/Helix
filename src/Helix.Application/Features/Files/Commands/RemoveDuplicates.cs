using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Files;
using Helix.Application.Abstractions.Handlers;
using Helix.Application.Core.Errors;
using Helix.Application.Core.Files;
using Helix.Application.Features.Files.Contracts;
using Helix.Domain.Users;
using Microsoft.Extensions.Logging;

namespace Helix.Application.Features.Files.Commands;

public sealed class RemoveDuplicates(
    IFileStore fileStore,
    ILoggedInUser loggedInUser,
    ILogger<RemoveDuplicates> logger) : IHandler
{
    public sealed record Request(string Root, IReadOnlyList<DuplicateRemoval> Removals);

    public async Task<Result<DuplicateRemovalResult>> Handle(Request request, CancellationToken cancellationToken = default)
    {
        Result<string> root = FolderPaths.Normalize(request.Root);
        if (root.IsFailure)
        {
            return Result.Failure<DuplicateRemovalResult>(root.Error);
        }

        if (request.Removals is null || request.Removals.All(removal => removal.DeletePaths.Count == 0))
        {
            return Result.Failure<DuplicateRemovalResult>(FileErrors.NothingSelected);
        }

        if (!loggedInUser.IsLoggedIn)
        {
            return Result.Failure<DuplicateRemovalResult>(AuthenticationErrors.InvalidPermissions);
        }

        StringComparison comparison = fileStore.PathComparison;

        List<(string Keep, List<string> Delete)> plan = [];

        foreach (DuplicateRemoval removal in request.Removals)
        {
            Result<string> keep = FolderPaths.Normalize(removal.KeepPath);
            if (keep.IsFailure || !FolderPaths.IsInside(keep.Value, root.Value, comparison))
            {
                return Result.Failure<DuplicateRemovalResult>(FileErrors.OutsideFolder);
            }

            List<string> deletes = [];

            foreach (string candidate in removal.DeletePaths)
            {
                Result<string> delete = FolderPaths.Normalize(candidate);
                if (delete.IsFailure ||
                    !FolderPaths.IsInside(delete.Value, root.Value, comparison) ||
                    string.Equals(delete.Value, root.Value, comparison))
                {
                    return Result.Failure<DuplicateRemovalResult>(FileErrors.OutsideFolder);
                }

                if (!string.Equals(delete.Value, keep.Value, comparison))
                {
                    deletes.Add(delete.Value);
                }
            }

            plan.Add((keep.Value, deletes));
        }

        int deleted = 0;
        int changed = 0;
        int failed = 0;
        long freed = 0;

        try
        {
            foreach ((string keepPath, List<string> deletePaths) in plan)
            {
                FileEntry? keep = fileStore.Describe(keepPath);
                if (keep is null)
                {
                    changed += deletePaths.Count;
                    continue;
                }

                string keepHash;

                try
                {
                    keepHash = await fileStore.HashAsync(keepPath, cancellationToken: cancellationToken);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    failed += deletePaths.Count;
                    continue;
                }

                foreach (string deletePath in deletePaths)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    try
                    {
                        FileEntry? copy = fileStore.Describe(deletePath);
                        if (copy is null || copy.Length != keep.Length)
                        {
                            changed++;
                            continue;
                        }

                        string hash = await fileStore.HashAsync(deletePath, cancellationToken: cancellationToken);
                        if (!string.Equals(hash, keepHash, StringComparison.Ordinal))
                        {
                            changed++;
                            continue;
                        }

                        fileStore.DeleteFile(deletePath);

                        deleted++;
                        freed += copy.Length;
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        logger.LogWarning("Removing a duplicate failed with {ExceptionType}.", ex.GetType().Name);

                        failed++;
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
        }

        logger.LogInformation(
            "Removed {Deleted} duplicate file(s); {Changed} had changed since the scan and {Failed} failed.",
            deleted,
            changed,
            failed);

        return new DuplicateRemovalResult(deleted, freed, changed, failed);
    }
}
