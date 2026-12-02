using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Files;
using Helix.Application.Abstractions.Handlers;
using Helix.Application.Core.Errors;
using Helix.Application.Core.Files;
using Helix.Application.Features.Files.Contracts;
using Helix.Domain.Users;

namespace Helix.Application.Features.Files.Queries;

public sealed class MeasureFolder(IFileStore fileStore, ILoggedInUser loggedInUser) : IHandler
{
    public sealed record Request(string Path);

    public Task<Result<FolderUsage>> Handle(Request request, CancellationToken cancellationToken = default)
    {
        Result<string> path = FolderPaths.Normalize(request.Path);
        if (path.IsFailure)
        {
            return Task.FromResult(Result.Failure<FolderUsage>(path.Error));
        }

        if (!loggedInUser.IsLoggedIn)
        {
            return Task.FromResult(Result.Failure<FolderUsage>(AuthenticationErrors.InvalidPermissions));
        }

        if (!fileStore.DirectoryExists(path.Value))
        {
            return Task.FromResult(Result.Failure<FolderUsage>(FileErrors.FolderUnavailable));
        }

        try
        {
            FileListing listing = fileStore.List(path.Value, cancellationToken);

            FolderNode root = FolderTree.Build(path.Value, listing, fileStore.PathComparison);

            return Task.FromResult<Result<FolderUsage>>(new FolderUsage(root, listing.Unreadable));
        }
        catch (OperationCanceledException)
        {
            return Task.FromResult(Result.Failure<FolderUsage>(FileErrors.Cancelled));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Task.FromResult(Result.Failure<FolderUsage>(FileErrors.FolderUnavailable));
        }
    }
}
