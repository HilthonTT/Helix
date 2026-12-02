using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Files;
using Helix.Application.Abstractions.Handlers;
using Helix.Application.Core.Errors;
using Helix.Application.Core.Files;
using Helix.Application.Features.Files.Contracts;
using Helix.Domain.Users;

namespace Helix.Application.Features.Files.Queries;

public sealed class FindDuplicates(IFileStore fileStore, ILoggedInUser loggedInUser) : IHandler
{
    public const long PartialHashBytes = 64 * 1024;

    public const long DefaultMinimumLength = 1;

    public sealed record Request(string Path, long MinimumLength = DefaultMinimumLength);

    public async Task<Result<DuplicateReport>> Handle(
        Request request,
        IProgress<FileProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        Result<string> path = FolderPaths.Normalize(request.Path);
        if (path.IsFailure)
        {
            return Result.Failure<DuplicateReport>(path.Error);
        }

        if (!loggedInUser.IsLoggedIn)
        {
            return Result.Failure<DuplicateReport>(AuthenticationErrors.InvalidPermissions);
        }

        string root = path.Value;

        if (!fileStore.DirectoryExists(root))
        {
            return Result.Failure<DuplicateReport>(FileErrors.FolderUnavailable);
        }

        try
        {
            progress?.Report(new FileProgress(FilePhase.Scanning, 0, 0, 0, 0));

            FileListing listing = fileStore.List(root, cancellationToken);

            long minimum = Math.Max(1, request.MinimumLength);

            List<List<FileEntry>> sameLength = [.. listing.Files
                .Where(file => file.Length >= minimum)
                .GroupBy(file => file.Length)
                .Where(group => group.Count() > 1)
                .Select(group => group.ToList())];

            var hasher = new Hasher(fileStore, root, progress, sameLength.Sum(group => group.Count), sameLength.Sum(group => group.Sum(HashCost)));

            List<DuplicateSet> sets = [];

            foreach (List<FileEntry> group in sameLength)
            {
                long length = group[0].Length;

                Dictionary<string, List<FileEntry>> byPartial = await hasher.GroupAsync(
                    group,
                    length > PartialHashBytes ? PartialHashBytes : null,
                    cancellationToken);

                foreach ((string partialHash, List<FileEntry> candidates) in byPartial.Where(pair => pair.Value.Count > 1))
                {
                    Dictionary<string, List<FileEntry>> byFull = length > PartialHashBytes
                        ? await hasher.GroupAsync(candidates, null, cancellationToken)
                        : new Dictionary<string, List<FileEntry>> { [partialHash] = candidates };

                    foreach ((string hash, List<FileEntry> copies) in byFull.Where(pair => pair.Value.Count > 1))
                    {
                        sets.Add(new DuplicateSet(
                            hash,
                            length,
                            [.. copies
                                .Select(copy => Path.Combine(root, copy.RelativePath))
                                .Order(StringComparer.FromComparison(fileStore.PathComparison))]));
                    }
                }
            }

            return new DuplicateReport(
                [.. sets.OrderByDescending(set => set.WastedBytes).ThenBy(set => set.Paths[0], StringComparer.Ordinal)],
                listing.Files.Count,
                listing.Unreadable + hasher.Unreadable);
        }
        catch (OperationCanceledException)
        {
            return Result.Failure<DuplicateReport>(FileErrors.Cancelled);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Result.Failure<DuplicateReport>(FileErrors.FolderUnavailable);
        }
    }

    private static long HashCost(FileEntry file) =>
        file.Length > PartialHashBytes ? PartialHashBytes + file.Length : file.Length;

    private sealed class Hasher(
        IFileStore fileStore,
        string root,
        IProgress<FileProgress>? progress,
        int total,
        long bytesTotal)
    {
        private int _done;
        private long _bytesDone;

        public int Unreadable { get; private set; }

        public async Task<Dictionary<string, List<FileEntry>>> GroupAsync(
            IEnumerable<FileEntry> files,
            long? firstBytes,
            CancellationToken cancellationToken)
        {
            Dictionary<string, List<FileEntry>> groups = new(StringComparer.Ordinal);

            foreach (FileEntry file in files)
            {
                cancellationToken.ThrowIfCancellationRequested();

                progress?.Report(new FileProgress(FilePhase.Hashing, _done, total, _bytesDone, bytesTotal));

                try
                {
                    string hash = await fileStore.HashAsync(
                        Path.Combine(root, file.RelativePath),
                        firstBytes,
                        cancellationToken);

                    if (!groups.TryGetValue(hash, out List<FileEntry>? group))
                    {
                        group = [];
                        groups[hash] = group;
                    }

                    group.Add(file);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Unreadable++;
                }

                _bytesDone += firstBytes ?? file.Length;

                if (firstBytes is null)
                {
                    _done++;
                }
            }

            return groups;
        }
    }
}
