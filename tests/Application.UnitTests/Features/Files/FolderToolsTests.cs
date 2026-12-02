using FluentAssertions;
using Helix.Application.Abstractions.Authentication;
using Helix.Application.Core.Errors;
using Helix.Application.Core.Files;
using Helix.Application.Features.Files.Commands;
using Helix.Application.Features.Files.Contracts;
using Helix.Application.Features.Files.Queries;
using Helix.Domain.SyncJobs;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Application.UnitTests.Features.Files;

public class FolderToolsTests
{
    private static readonly string Source = FakeFileStore.Root("source");
    private static readonly string Destination = FakeFileStore.Root("destination");

    private readonly FakeFileStore _store = new();
    private readonly ILoggedInUser _loggedInUser = Substitute.For<ILoggedInUser>();

    public FolderToolsTests()
    {
        _loggedInUser.IsLoggedIn.Returns(true);
        _loggedInUser.UserId.Returns(Guid.NewGuid());
    }

    private static string In(string root, params string[] parts) => Path.Combine([root, .. parts]);

    [Fact]
    public void Normalize_Should_RejectRelativeAndEmptyPaths()
    {
        FolderPaths.Normalize("").Error.Should().Be(FileErrors.PathRequired);
        FolderPaths.Normalize("relative/folder").Error.Should().Be(FileErrors.PathInvalid);
    }

    [Fact]
    public void Normalize_Should_TrimTrailingSeparators()
    {
        Result<string> result = FolderPaths.Normalize(Source + Path.DirectorySeparatorChar);

        result.Value.Should().Be(Source);
    }

    [Fact]
    public void AreSameOrNested_Should_NotConfuseSiblingPrefixes()
    {
        FolderPaths.AreSameOrNested(In(Source, "a"), In(Source, "ab"), StringComparison.Ordinal).Should().BeFalse();
        FolderPaths.AreSameOrNested(In(Source, "a"), In(Source, "a", "b"), StringComparison.Ordinal).Should().BeTrue();
    }

    [Fact]
    public async Task Compare_Should_SortFilesIntoMissingExtraAndDifferent()
    {
        _store
            .File(In(Source, "same.txt"), "same")
            .File(In(Source, "new.txt"), "new")
            .File(In(Source, "changed.txt"), "version two", FakeFileStore.Noon.AddHours(1))
            .File(In(Destination, "same.txt"), "same")
            .File(In(Destination, "changed.txt"), "version one")
            .File(In(Destination, "old.txt"), "old");

        var handler = new CompareFolders(_store, _loggedInUser);

        Result<FolderComparison> result = await handler.Handle(
            new CompareFolders.Request(Source, Destination, FileComparison.SizeAndTime));

        result.IsSuccess.Should().BeTrue();
        result.Value.OnlyInSource.Select(file => file.RelativePath).Should().Equal("new.txt");
        result.Value.OnlyInDestination.Select(file => file.RelativePath).Should().Equal("old.txt");
        result.Value.Different.Select(file => file.RelativePath).Should().Equal("changed.txt");
        result.Value.Identical.Should().Be(1);
    }

    [Fact]
    public async Task Compare_Should_TolerateSmallTimeDifferences_ButCatchContentByChecksum()
    {
        _store
            .File(In(Source, "a.txt"), "aaaa", FakeFileStore.Noon)
            .File(In(Destination, "a.txt"), "bbbb", FakeFileStore.Noon.AddSeconds(1));

        var handler = new CompareFolders(_store, _loggedInUser);

        Result<FolderComparison> byTime = await handler.Handle(
            new CompareFolders.Request(Source, Destination, FileComparison.SizeAndTime));
        Result<FolderComparison> byChecksum = await handler.Handle(
            new CompareFolders.Request(Source, Destination, FileComparison.Checksum));

        byTime.Value.IsInSync.Should().BeTrue();
        byChecksum.Value.Different.Should().ContainSingle();
    }

    [Fact]
    public async Task Compare_Should_RefuseNestedFolders()
    {
        _store.Folder(In(Source, "inner"));

        var handler = new CompareFolders(_store, _loggedInUser);

        Result<FolderComparison> result = await handler.Handle(
            new CompareFolders.Request(Source, In(Source, "inner"), FileComparison.SizeAndTime));

        result.Error.Should().Be(FileErrors.SameOrNested);
    }

    [Fact]
    public async Task Measure_Should_TotalFoldersAndSortThemBySize()
    {
        _store
            .File(In(Source, "small", "a.bin"), "12")
            .File(In(Source, "big", "b.bin"), "1234567890")
            .File(In(Source, "big", "deep", "c.bin"), "12345")
            .File(In(Source, "loose.bin"), "1");

        var handler = new MeasureFolder(_store, _loggedInUser);

        Result<FolderUsage> result = await handler.Handle(new MeasureFolder.Request(Source));

        FolderNode root = result.Value.Root;
        root.Bytes.Should().Be(18);
        root.Files.Should().Be(4);
        root.OwnBytes.Should().Be(1);
        root.Children.Select(child => child.Name).Should().Equal("big", "small");
        root.Children[0].Bytes.Should().Be(15);
        root.Children[0].Children.Single().Path.Should().Be(In(Source, "big", "deep"));
    }

    [Fact]
    public async Task FindDuplicates_Should_GroupIdenticalContent_AndIgnoreSameSizeDifferentContent()
    {
        _store
            .File(In(Source, "a.jpg"), "photo")
            .File(In(Source, "copy", "a.jpg"), "photo")
            .File(In(Source, "other.jpg"), "PHOTO")
            .File(In(Source, "unique.txt"), "something else");

        var handler = new FindDuplicates(_store, _loggedInUser);

        Result<DuplicateReport> result = await handler.Handle(new FindDuplicates.Request(Source));

        DuplicateSet set = result.Value.Sets.Should().ContainSingle().Subject;
        set.Paths.Should().BeEquivalentTo([In(Source, "a.jpg"), In(Source, "copy", "a.jpg")]);
        result.Value.WastedBytes.Should().Be(5);
    }

    [Fact]
    public async Task FindDuplicates_Should_CompareWholeFiles_WhenTheFirstBlockMatches()
    {
        string head = new('x', (int)FindDuplicates.PartialHashBytes);

        _store
            .File(In(Source, "one.bin"), head + "A")
            .File(In(Source, "two.bin"), head + "B");

        var handler = new FindDuplicates(_store, _loggedInUser);

        Result<DuplicateReport> result = await handler.Handle(new FindDuplicates.Request(Source));

        result.Value.Sets.Should().BeEmpty();
    }

    [Fact]
    public async Task RemoveDuplicates_Should_DeleteOnlyCopiesThatStillMatchTheKeptFile()
    {
        _store
            .File(In(Source, "keep.txt"), "same")
            .File(In(Source, "copy1.txt"), "same")
            .File(In(Source, "copy2.txt"), "edit");

        var handler = new RemoveDuplicates(_store, _loggedInUser, NullLogger<RemoveDuplicates>.Instance);

        Result<DuplicateRemovalResult> result = await handler.Handle(new RemoveDuplicates.Request(
            Source,
            [new DuplicateRemoval(In(Source, "keep.txt"), [In(Source, "copy1.txt"), In(Source, "copy2.txt")])]));

        result.Value.Deleted.Should().Be(1);
        result.Value.Changed.Should().Be(1);
        _store.Has(In(Source, "keep.txt")).Should().BeTrue();
        _store.Has(In(Source, "copy2.txt")).Should().BeTrue();
        _store.Has(In(Source, "copy1.txt")).Should().BeFalse();
    }

    [Fact]
    public async Task RemoveDuplicates_Should_RefusePathsOutsideTheScannedFolder()
    {
        _store
            .File(In(Source, "keep.txt"), "same")
            .File(In(Destination, "copy.txt"), "same");

        var handler = new RemoveDuplicates(_store, _loggedInUser, NullLogger<RemoveDuplicates>.Instance);

        Result<DuplicateRemovalResult> result = await handler.Handle(new RemoveDuplicates.Request(
            Source,
            [new DuplicateRemoval(In(Source, "keep.txt"), [In(Destination, "copy.txt")])]));

        result.Error.Should().Be(FileErrors.OutsideFolder);
        _store.Deleted.Should().BeEmpty();
    }
}
