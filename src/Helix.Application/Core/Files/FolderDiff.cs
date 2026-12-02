using Helix.Application.Abstractions.Files;
using Helix.Application.Features.Files.Contracts;
using Helix.Domain.SyncJobs;

namespace Helix.Application.Core.Files;

public static class FolderDiff
{
    public static readonly TimeSpan TimeTolerance = TimeSpan.FromSeconds(2);

    public static async Task<FolderComparison> CompareAsync(
        IFileStore fileStore,
        string sourceRoot,
        FileListing source,
        string destinationRoot,
        FileListing destination,
        FileComparison comparison,
        IProgress<FileProgress>? progress,
        CancellationToken cancellationToken)
    {
        StringComparer comparer = StringComparer.FromComparison(fileStore.PathComparison);

        Dictionary<string, FileEntry> destinationFiles = new(comparer);
        foreach (FileEntry file in destination.Files)
        {
            destinationFiles.TryAdd(file.RelativePath, file);
        }

        HashSet<string> sourcePaths = new(comparer);

        List<FileDifference> onlyInSource = [];
        List<FileDifference> different = [];
        List<(FileEntry Source, FileEntry Destination)> toHash = [];

        int identical = 0;

        foreach (FileEntry file in source.Files)
        {
            if (!sourcePaths.Add(file.RelativePath))
            {
                continue;
            }

            if (!destinationFiles.TryGetValue(file.RelativePath, out FileEntry? match))
            {
                onlyInSource.Add(new FileDifference(file.RelativePath, file.Length, null, file.LastWriteUtc, null));
                continue;
            }

            if (file.Length != match.Length)
            {
                different.Add(Difference(file, match));
                continue;
            }

            if (comparison == FileComparison.Checksum)
            {
                toHash.Add((file, match));
                continue;
            }

            if (IsSameTime(file.LastWriteUtc, match.LastWriteUtc))
            {
                identical++;
            }
            else
            {
                different.Add(Difference(file, match));
            }
        }

        long hashTotal = toHash.Sum(pair => pair.Source.Length * 2);
        long hashed = 0;
        int done = 0;
        int sourceUnreadable = source.Unreadable;
        int destinationUnreadable = destination.Unreadable;

        foreach ((FileEntry sourceFile, FileEntry destinationFile) in toHash)
        {
            cancellationToken.ThrowIfCancellationRequested();

            progress?.Report(new FileProgress(FilePhase.Hashing, done, toHash.Count, hashed, hashTotal));

            hashed += sourceFile.Length * 2;
            done++;

            string? sourceHash = await TryHashAsync(
                fileStore,
                Path.Combine(sourceRoot, sourceFile.RelativePath),
                cancellationToken);

            if (sourceHash is null)
            {
                sourceUnreadable++;
                continue;
            }

            string? destinationHash = await TryHashAsync(
                fileStore,
                Path.Combine(destinationRoot, destinationFile.RelativePath),
                cancellationToken);

            if (destinationHash is null)
            {
                destinationUnreadable++;
                continue;
            }

            if (string.Equals(sourceHash, destinationHash, StringComparison.Ordinal))
            {
                identical++;
            }
            else
            {
                different.Add(Difference(sourceFile, destinationFile));
            }
        }

        List<FileDifference> onlyInDestination = [.. destination.Files
            .Where(file => !sourcePaths.Contains(file.RelativePath))
            .Select(file => new FileDifference(file.RelativePath, null, file.Length, null, file.LastWriteUtc))];

        return new FolderComparison(
            Sorted(onlyInSource, comparer),
            Sorted(onlyInDestination, comparer),
            Sorted(different, comparer),
            identical,
            sourceUnreadable,
            destinationUnreadable);
    }

    private static async Task<string?> TryHashAsync(
        IFileStore fileStore,
        string path,
        CancellationToken cancellationToken)
    {
        try
        {
            return await fileStore.HashAsync(path, cancellationToken: cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static bool IsSameTime(DateTime first, DateTime second) =>
        (first - second).Duration() <= TimeTolerance;

    private static FileDifference Difference(FileEntry source, FileEntry destination) =>
        new(source.RelativePath, source.Length, destination.Length, source.LastWriteUtc, destination.LastWriteUtc);

    private static List<FileDifference> Sorted(List<FileDifference> differences, StringComparer comparer) =>
        [.. differences.OrderBy(difference => difference.RelativePath, comparer)];
}
