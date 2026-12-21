using Helix.Application.Abstractions.Files;
using System.Security.Cryptography;
using System.Text;

namespace Application.UnitTests.Features.Files;

internal sealed class FakeFileStore : IFileStore
{
    private readonly Dictionary<string, (string Content, DateTime LastWriteUtc)> _files = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _directories = new(StringComparer.OrdinalIgnoreCase);

    public static readonly DateTime Noon = new(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);

    public StringComparison PathComparison => StringComparison.OrdinalIgnoreCase;

    public HashSet<string> Unreadable { get; } = new(StringComparer.OrdinalIgnoreCase);

    public HashSet<string> Locked { get; } = new(StringComparer.OrdinalIgnoreCase);

    public HashSet<string> Uncopyable { get; } = new(StringComparer.OrdinalIgnoreCase);

    public List<string> Deleted { get; } = [];

    public List<string> Copied { get; } = [];

    public static string Root(string name) => Path.Combine(Path.GetTempPath(), "helix-tests", name);

    public FakeFileStore Folder(string path)
    {
        for (string? current = path; !string.IsNullOrEmpty(current); current = Path.GetDirectoryName(current))
        {
            _directories.Add(current);
        }

        return this;
    }

    public FakeFileStore File(string path, string content, DateTime? lastWriteUtc = null)
    {
        _files[path] = (content, lastWriteUtc ?? Noon);

        return Folder(Path.GetDirectoryName(path)!);
    }

    public bool Has(string path) => _files.ContainsKey(path);

    public string Content(string path) => _files[path].Content;

    public bool DirectoryExists(string path) => _directories.Contains(path);

    public FileEntry? Describe(string path) =>
        _files.TryGetValue(path, out var file)
            ? new FileEntry(Path.GetFileName(path), file.Content.Length, file.LastWriteUtc)
            : null;

    public FileListing List(string root, CancellationToken cancellationToken = default)
    {
        if (!_directories.Contains(root))
        {
            throw new DirectoryNotFoundException();
        }

        string prefix = root + Path.DirectorySeparatorChar;

        List<FileEntry> files = [.. _files
            .Where(pair => pair.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .Where(pair => !Unreadable.Any(folder => pair.Key.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
            .Select(pair => new FileEntry(pair.Key[prefix.Length..], pair.Value.Content.Length, pair.Value.LastWriteUtc))];

        int unreadable = Unreadable.Count(folder => folder.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

        return new FileListing(files, unreadable);
    }

    public Task<string> HashAsync(string path, long? firstBytes = null, CancellationToken cancellationToken = default)
    {
        if (Locked.Contains(path))
        {
            throw new IOException("The file is in use.");
        }

        string content = _files[path].Content;

        if (firstBytes is long limit && limit < content.Length)
        {
            content = content[..(int)limit];
        }

        return Task.FromResult(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content))));
    }

    public Task CopyAsync(string sourcePath, string destinationPath, CancellationToken cancellationToken = default)
    {
        if (Uncopyable.Contains(sourcePath))
        {
            throw new IOException("The file is in use.");
        }

        Copied.Add(destinationPath);

        File(destinationPath, _files[sourcePath].Content, _files[sourcePath].LastWriteUtc);

        return Task.CompletedTask;
    }

    public bool RefuseNewFolders { get; set; }

    public void CreateDirectory(string path)
    {
        if (RefuseNewFolders)
        {
            throw new UnauthorizedAccessException();
        }

        Folder(path);
    }

    public void DeleteFile(string path)
    {
        Deleted.Add(path);

        _files.Remove(path);
    }

    public bool TryRemoveEmptyDirectory(string path)
    {
        string prefix = path + Path.DirectorySeparatorChar;

        if (_files.Keys.Any(file => file.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) ||
            _directories.Any(directory => directory.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        return _directories.Remove(path);
    }
}
