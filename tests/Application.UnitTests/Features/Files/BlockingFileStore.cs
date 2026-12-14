using Helix.Application.Abstractions.Files;

namespace Application.UnitTests.Features.Files;

internal sealed class BlockingFileStore(IFileStore inner, Task release) : IFileStore
{
    private readonly TaskCompletionSource _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task Entered => _entered.Task;

    public StringComparison PathComparison => inner.PathComparison;

    public bool DirectoryExists(string path) => inner.DirectoryExists(path);

    public FileEntry? Describe(string path) => inner.Describe(path);

    public FileListing List(string root, CancellationToken cancellationToken = default) => inner.List(root, cancellationToken);

    public Task<string> HashAsync(string path, long? firstBytes = null, CancellationToken cancellationToken = default) =>
        inner.HashAsync(path, firstBytes, cancellationToken);

    public async Task CopyAsync(string sourcePath, string destinationPath, CancellationToken cancellationToken = default)
    {
        _entered.TrySetResult();

        await release;

        await inner.CopyAsync(sourcePath, destinationPath, cancellationToken);
    }

    public void CreateDirectory(string path) => inner.CreateDirectory(path);

    public void DeleteFile(string path) => inner.DeleteFile(path);

    public bool TryRemoveEmptyDirectory(string path) => inner.TryRemoveEmptyDirectory(path);
}
