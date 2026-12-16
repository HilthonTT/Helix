using FluentAssertions;
using Helix.Application.Abstractions.Files;
using Helix.Infrastructure.Files;

namespace Infrastructure.UnitTests.Files;

public sealed class FileStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "helix-filestore-" + Guid.NewGuid().ToString("N"));
    private readonly FileStore _store = new();

    public FileStoreTests()
    {
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private string Write(string relative, string content, DateTime? lastWriteUtc = null)
    {
        string path = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);

        if (lastWriteUtc is DateTime time)
        {
            File.SetLastWriteTimeUtc(path, time);
        }

        return path;
    }

    [Fact]
    public void List_Should_ReturnRelativePathsOfEveryFile_AndSkipPartialCopies()
    {
        Write(Path.Combine("src", "a.txt"), "a");
        Write(Path.Combine("src", "deep", "b.txt"), "bb");
        Write(Path.Combine("src", "deep", "c.txt" + FileStore.PartialSuffix), "half");

        FileListing listing = _store.List(Path.Combine(_root, "src"));

        listing.Files.Select(file => file.RelativePath)
            .Should().BeEquivalentTo(["a.txt", Path.Combine("deep", "b.txt")]);
        listing.TotalBytes.Should().Be(3);
    }

    [Fact]
    public void List_Should_CountALinkedFolder_AsUnreadable_InsteadOfDroppingIt()
    {
        Write(Path.Combine("src", "a.txt"), "a");
        Write(Path.Combine("elsewhere", "b.txt"), "b");

        try
        {
            Directory.CreateSymbolicLink(Path.Combine(_root, "src", "moved"), Path.Combine(_root, "elsewhere"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Assert.Skip("Creating a symbolic link needs Developer Mode or elevation here.");
        }

        FileListing listing = _store.List(Path.Combine(_root, "src"));

        listing.Files.Select(file => file.RelativePath).Should().Equal("a.txt");
        listing.Unreadable.Should().Be(1);
    }

    [Fact]
    public void List_Should_Throw_WhenTheRootIsMissing()
    {
        Action act = () => _store.List(Path.Combine(_root, "missing"));

        act.Should().Throw<DirectoryNotFoundException>();
    }

    [Fact]
    public async Task Copy_Should_CreateFolders_OverwriteReadOnlyTargets_AndKeepTheModifiedTime()
    {
        DateTime stamp = new(2025, 5, 4, 3, 2, 0, DateTimeKind.Utc);
        string source = Write("a.txt", "fresh", stamp);
        string target = Write(Path.Combine("out", "nested", "a.txt"), "stale");
        File.SetAttributes(target, FileAttributes.ReadOnly);

        await _store.CopyAsync(source, target);

        File.ReadAllText(target).Should().Be("fresh");
        File.GetLastWriteTimeUtc(target).Should().Be(stamp);
        File.Exists(target + FileStore.PartialSuffix).Should().BeFalse();
    }

    [Fact]
    public async Task Hash_Should_MatchForEqualContent_AndHonourThePrefixLength()
    {
        string first = Write("one.bin", "same-start-AAAA");
        string second = Write("two.bin", "same-start-BBBB");

        (await _store.HashAsync(first)).Should().NotBe(await _store.HashAsync(second));
        (await _store.HashAsync(first, 10)).Should().Be(await _store.HashAsync(second, 10));
    }

    [Fact]
    public void TryRemoveEmptyDirectory_Should_LeaveFoldersThatStillHoldFiles()
    {
        Write(Path.Combine("full", "keep.txt"), "k");
        Directory.CreateDirectory(Path.Combine(_root, "empty"));

        _store.TryRemoveEmptyDirectory(Path.Combine(_root, "full")).Should().BeFalse();
        _store.TryRemoveEmptyDirectory(Path.Combine(_root, "empty")).Should().BeTrue();
        Directory.Exists(Path.Combine(_root, "empty")).Should().BeFalse();
    }
}
