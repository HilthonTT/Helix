using Helix.Application.Abstractions.Files;
using System.Security.Cryptography;

namespace Helix.Infrastructure.Files;

internal sealed class FileStore : IFileStore
{
    public const string PartialSuffix = ".helix-partial";

    private const int BufferSize = 1024 * 1024;

    private static readonly EnumerationOptions Enumeration = new()
    {
        RecurseSubdirectories = false,
        IgnoreInaccessible = false,
        AttributesToSkip = FileAttributes.System,
        ReturnSpecialDirectories = false,
    };

    public StringComparison PathComparison =>
        OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() || OperatingSystem.IsMacCatalyst()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

    public bool DirectoryExists(string path) => Directory.Exists(path);

    public FileEntry? Describe(string path)
    {
        var info = new FileInfo(path);

        return info.Exists ? new FileEntry(info.Name, info.Length, info.LastWriteTimeUtc) : null;
    }

    public FileListing List(string root, CancellationToken cancellationToken = default)
    {
        var rootInfo = new DirectoryInfo(root);
        if (!rootInfo.Exists)
        {
            throw new DirectoryNotFoundException();
        }

        List<FileEntry> files = [];
        int unreadable = 0;

        Stack<DirectoryInfo> pending = new();
        pending.Push(rootInfo);

        bool atRoot = true;

        while (pending.TryPop(out DirectoryInfo? directory))
        {
            cancellationToken.ThrowIfCancellationRequested();

            List<FileSystemInfo> entries;

            try
            {
                entries = [.. directory.EnumerateFileSystemInfos("*", Enumeration)];
            }
            catch (Exception ex) when (!atRoot && ex is IOException or UnauthorizedAccessException)
            {
                unreadable++;
                continue;
            }

            atRoot = false;

            foreach (FileSystemInfo entry in entries)
            {
                if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
                {
                    unreadable++;
                    continue;
                }

                if (entry is DirectoryInfo child)
                {
                    pending.Push(child);
                    continue;
                }

                if (entry is not FileInfo file || file.Name.EndsWith(PartialSuffix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                try
                {
                    files.Add(new FileEntry(
                        Path.GetRelativePath(rootInfo.FullName, file.FullName),
                        file.Length,
                        file.LastWriteTimeUtc));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    unreadable++;
                }
            }
        }

        return new FileListing(files, unreadable);
    }

    public async Task<string> HashAsync(string path, long? firstBytes = null, CancellationToken cancellationToken = default)
    {
        await using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete,
            BufferSize,
            FileOptions.Asynchronous | FileOptions.SequentialScan);

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

        byte[] buffer = new byte[BufferSize];
        long remaining = firstBytes ?? long.MaxValue;

        while (remaining > 0)
        {
            int wanted = (int)Math.Min(buffer.Length, remaining);
            int read = await stream.ReadAsync(buffer.AsMemory(0, wanted), cancellationToken);
            if (read == 0)
            {
                break;
            }

            hash.AppendData(buffer, 0, read);
            remaining -= read;
        }

        return Convert.ToHexString(hash.GetHashAndReset());
    }

    public async Task CopyAsync(string sourcePath, string destinationPath, CancellationToken cancellationToken = default)
    {
        string? folder = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrEmpty(folder))
        {
            Directory.CreateDirectory(folder);
        }

        string partial = destinationPath + PartialSuffix;

        try
        {
            DateTime lastWriteUtc = File.GetLastWriteTimeUtc(sourcePath);

            await using (var source = new FileStream(
                sourcePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete,
                BufferSize,
                FileOptions.Asynchronous | FileOptions.SequentialScan))
            await using (var target = new FileStream(
                partial,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                BufferSize,
                FileOptions.Asynchronous))
            {
                await source.CopyToAsync(target, BufferSize, cancellationToken);
            }

            File.SetLastWriteTimeUtc(partial, lastWriteUtc);

            ClearReadOnly(destinationPath);

            File.Move(partial, destinationPath, overwrite: true);
        }
        catch
        {
            TryDelete(partial);

            throw;
        }
    }

    public void CreateDirectory(string path) => Directory.CreateDirectory(path);

    public void DeleteFile(string path)
    {
        ClearReadOnly(path);

        File.Delete(path);
    }

    public bool TryRemoveEmptyDirectory(string path)
    {
        if (!Directory.Exists(path) || Directory.EnumerateFileSystemEntries(path).Any())
        {
            return false;
        }

        Directory.Delete(path);

        return true;
    }

    private static void ClearReadOnly(string path)
    {
        var info = new FileInfo(path);

        if (info.Exists && info.IsReadOnly)
        {
            info.IsReadOnly = false;
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
