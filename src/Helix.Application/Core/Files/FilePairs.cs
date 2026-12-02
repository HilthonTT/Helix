using Helix.Application.Abstractions.Files;
using Helix.Application.Core.Errors;

namespace Helix.Application.Core.Files;

public static class FilePairs
{
    public static Result<(string Source, string Destination)> Validate(
        IFileStore fileStore,
        string? source,
        string? destination)
    {
        Result<string> sourcePath = FolderPaths.Normalize(source);
        if (sourcePath.IsFailure)
        {
            return Result.Failure<(string, string)>(sourcePath.Error);
        }

        Result<string> destinationPath = FolderPaths.Normalize(destination);
        if (destinationPath.IsFailure)
        {
            return Result.Failure<(string, string)>(destinationPath.Error);
        }

        if (FolderPaths.AreSameOrNested(sourcePath.Value, destinationPath.Value, fileStore.PathComparison))
        {
            return Result.Failure<(string, string)>(FileErrors.SameOrNested);
        }

        return (sourcePath.Value, destinationPath.Value);
    }
}
