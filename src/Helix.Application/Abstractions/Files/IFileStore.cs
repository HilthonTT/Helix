namespace Helix.Application.Abstractions.Files;

public interface IFileStore
{
    StringComparison PathComparison { get; }

    bool DirectoryExists(string path);

    FileEntry? Describe(string path);

    FileListing List(string root, CancellationToken cancellationToken = default);

    Task<string> HashAsync(string path, long? firstBytes = null, CancellationToken cancellationToken = default);

    Task CopyAsync(string sourcePath, string destinationPath, CancellationToken cancellationToken = default);

    void CreateDirectory(string path);

    void DeleteFile(string path);

    bool TryRemoveEmptyDirectory(string path);
}
