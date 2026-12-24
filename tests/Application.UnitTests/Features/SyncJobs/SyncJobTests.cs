using Application.UnitTests.Features.Files;
using FluentAssertions;
using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Connector;
using Helix.Application.Abstractions.Data;
using Helix.Application.Core.Errors;
using Helix.Application.Features.SyncJobs.Commands;
using Helix.Application.Features.SyncJobs.Contracts;
using Helix.Domain.Drives;
using Helix.Domain.SyncJobs;
using Helix.Domain.Users;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Application.UnitTests.Features.SyncJobs;

public class SyncJobTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly string Source = FakeFileStore.Root("source");
    private static readonly string Destination = FakeFileStore.Root("backup");

    private readonly FakeFileStore _store = new();
    private readonly ISyncJobRepository _repository = Substitute.For<ISyncJobRepository>();
    private readonly IDriveRepository _driveRepository = Substitute.For<IDriveRepository>();
    private readonly INasConnector _connector = Substitute.For<INasConnector>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly ILoggedInUser _loggedInUser = Substitute.For<ILoggedInUser>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();

    public SyncJobTests()
    {
        _loggedInUser.IsLoggedIn.Returns(true);
        _loggedInUser.UserId.Returns(UserId);
        _clock.UtcNow.Returns(FakeFileStore.Noon);
        _driveRepository.GetAsNoTrackingAsync(UserId, Arg.Any<CancellationToken>()).Returns([]);
        _repository.IsNameUniqueAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(true);

        _store.Folder(Path.GetPathRoot(Source)!);
    }

    private static string In(string root, params string[] parts) => Path.Combine([root, .. parts]);

    private SyncJob GivenJob(SyncMode mode, Guid? userId = null, FileComparison comparison = FileComparison.SizeAndTime)
    {
        var job = SyncJob.Create(userId ?? UserId, "Backup", Source, Destination, mode, comparison);

        _repository.GetByIdAsync(job.Id, Arg.Any<CancellationToken>()).Returns(job);

        return job;
    }

    private RunSyncJob Handler() =>
        new(_repository, _driveRepository, _connector, _unitOfWork, _loggedInUser, _store, _clock, NullLogger<RunSyncJob>.Instance);

    private void GivenDriveMountedAt(string folder, bool connected)
    {
        _driveRepository.GetAsNoTrackingAsync(UserId, Arg.Any<CancellationToken>())
            .Returns([Drive.Create(UserId, "Z", "nas.local", "Media", "hans", "secret")]);
        _connector.GetMountPath("Z").Returns(folder);
        _connector.IsConnected("Z").Returns(connected);
    }

    [Fact]
    public async Task Run_Should_RefuseTheFolderLeftBehindByADisconnectedDestinationDrive()
    {
        _store.File(In(Source, "a.txt"), "a").Folder(Destination);
        GivenDriveMountedAt(Destination, connected: false);

        SyncJob job = GivenJob(SyncMode.Copy);

        Result<SyncJobRun> result = await Handler().Handle(new RunSyncJob.Request(job.Id));

        result.Error.Should().Be(FileErrors.FolderUnavailable);
        _store.Copied.Should().BeEmpty();
    }

    [Fact]
    public async Task Run_Should_RefuseTheFolderLeftBehindByADisconnectedSourceDrive()
    {
        _store.Folder(Source).Folder(Destination);
        GivenDriveMountedAt(Source, connected: false);

        SyncJob job = GivenJob(SyncMode.Copy);

        Result<SyncJobRun> result = await Handler().Handle(new RunSyncJob.Request(job.Id));

        result.Error.Should().Be(FileErrors.SourceUnavailable);
    }

    [Fact]
    public async Task Run_Should_CopyToAConnectedDrive()
    {
        _store.File(In(Source, "a.txt"), "a").Folder(Destination);
        GivenDriveMountedAt(Destination, connected: true);

        SyncJob job = GivenJob(SyncMode.Copy);

        Result<SyncJobRun> result = await Handler().Handle(new RunSyncJob.Request(job.Id));

        result.Value.Copied.Should().Be(1);
    }

    [Fact]
    public async Task Copy_Should_AddNewAndChangedFiles_AndNeverDelete()
    {
        _store
            .File(In(Source, "a.txt"), "new")
            .File(In(Source, "sub", "b.txt"), "changed!")
            .File(In(Destination, "sub", "b.txt"), "old")
            .File(In(Destination, "extra.txt"), "keep me");

        SyncJob job = GivenJob(SyncMode.Copy);

        Result<SyncJobRun> result = await Handler().Handle(new RunSyncJob.Request(job.Id));

        result.Value.Copied.Should().Be(2);
        result.Value.Deleted.Should().Be(0);
        _store.Content(In(Destination, "sub", "b.txt")).Should().Be("changed!");
        _store.Has(In(Destination, "extra.txt")).Should().BeTrue();
        job.LastRunCopied.Should().Be(2);
        job.LastRunOnUtc.Should().Be(FakeFileStore.Noon);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Mirror_Should_DeleteExtraFiles_AndTheirEmptiedFolders()
    {
        _store
            .File(In(Source, "a.txt"), "a")
            .File(In(Destination, "a.txt"), "a")
            .File(In(Destination, "gone", "old.txt"), "old");

        SyncJob job = GivenJob(SyncMode.Mirror);

        Result<SyncJobRun> result = await Handler().Handle(new RunSyncJob.Request(job.Id));

        result.Value.Deleted.Should().Be(1);
        result.Value.Unchanged.Should().Be(1);
        _store.Has(In(Destination, "gone", "old.txt")).Should().BeFalse();
        _store.DirectoryExists(In(Destination, "gone")).Should().BeFalse();
    }

    [Fact]
    public async Task DryRun_Should_ReportThePlan_WithoutTouchingAnything()
    {
        _store
            .File(In(Source, "a.txt"), "a")
            .File(In(Destination, "old.txt"), "old");

        SyncJob job = GivenJob(SyncMode.Mirror);

        Result<SyncJobRun> result = await Handler().Handle(new RunSyncJob.Request(job.Id, DryRun: true));

        result.Value.DryRun.Should().BeTrue();
        result.Value.Copies.Should().Equal("a.txt");
        result.Value.Deletions.Should().Equal("old.txt");
        _store.Copied.Should().BeEmpty();
        _store.Deleted.Should().BeEmpty();
        job.LastRunOnUtc.Should().BeNull();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Mirror_Should_HoldDeletions_WhenPartOfTheSourceCouldNotBeRead()
    {
        _store
            .File(In(Source, "a.txt"), "a")
            .File(In(Source, "locked", "secret.txt"), "s")
            .File(In(Destination, "locked", "secret.txt"), "s");
        _store.Unreadable.Add(In(Source, "locked"));

        SyncJob job = GivenJob(SyncMode.Mirror);

        Result<SyncJobRun> result = await Handler().Handle(new RunSyncJob.Request(job.Id));

        result.Value.DeletionsHeld.Should().BeTrue();
        _store.Deleted.Should().BeEmpty();
        _store.Has(In(Destination, "locked", "secret.txt")).Should().BeTrue();
    }

    [Fact]
    public async Task Mirror_Should_KeepTheOldCopyOfAMovedFile_WhenCopyingItFails()
    {
        _store
            .File(In(Source, "a.txt"), "new")
            .File(In(Source, "moved", "photo.jpg"), "photo")
            .File(In(Destination, "photo.jpg"), "photo");
        _store.Uncopyable.Add(In(Source, "moved", "photo.jpg"));

        SyncJob job = GivenJob(SyncMode.Mirror);

        Result<SyncJobRun> result = await Handler().Handle(new RunSyncJob.Request(job.Id));

        result.Value.Copied.Should().Be(1);
        result.Value.Failed.Should().Be(1);
        result.Value.Deleted.Should().Be(0);
        result.Value.DeletionsHeldByFailures.Should().BeTrue();
        _store.Has(In(Destination, "photo.jpg")).Should().BeTrue();
    }

    [Fact]
    public async Task Mirror_Should_DeleteOnlyWhatWasApproved()
    {
        _store
            .File(In(Source, "a.txt"), "a")
            .File(In(Destination, "a.txt"), "a")
            .File(In(Destination, "shown.txt"), "old")
            .File(In(Destination, "appeared.txt"), "later");

        SyncJob job = GivenJob(SyncMode.Mirror);

        Result<SyncJobRun> result = await Handler().Handle(
            new RunSyncJob.Request(job.Id, ApprovedDeletions: ["SHOWN.txt"]));

        result.Value.Deleted.Should().Be(1);
        result.Value.DeletionsUnconfirmed.Should().Be(1);
        _store.Has(In(Destination, "shown.txt")).Should().BeFalse();
        _store.Has(In(Destination, "appeared.txt")).Should().BeTrue();
    }

    [Fact]
    public async Task PlanningDeletions_Should_NotReadAnyFile_ForAChecksumJob()
    {
        _store
            .File(In(Source, "a.txt"), "a")
            .File(In(Destination, "a.txt"), "a")
            .File(In(Destination, "old.txt"), "old");
        _store.Locked.Add(In(Source, "a.txt"));

        SyncJob job = GivenJob(SyncMode.Mirror, comparison: FileComparison.Checksum);

        Result<SyncJobRun> result = await Handler().Handle(
            new RunSyncJob.Request(job.Id, DryRun: true, DeletionsOnly: true));

        result.Value.Deletions.Should().Equal("old.txt");
        result.Value.Unreadable.Should().Be(0);
        _store.Deleted.Should().BeEmpty();
    }

    [Fact]
    public async Task Checksum_Should_SkipALockedFile_AndHoldDeletions_InsteadOfFailingTheRun()
    {
        _store
            .File(In(Source, "a.txt"), "new")
            .File(In(Source, "mailbox.pst"), "live")
            .File(In(Destination, "mailbox.pst"), "copy")
            .File(In(Destination, "old.txt"), "old");
        _store.Locked.Add(In(Source, "mailbox.pst"));

        SyncJob job = GivenJob(SyncMode.Mirror, comparison: FileComparison.Checksum);

        Result<SyncJobRun> result = await Handler().Handle(new RunSyncJob.Request(job.Id));

        result.IsSuccess.Should().BeTrue();
        result.Value.Copied.Should().Be(1);
        result.Value.Unreadable.Should().Be(1);
        result.Value.DeletionsHeld.Should().BeTrue();
        _store.Deleted.Should().BeEmpty();
        _store.Content(In(Destination, "mailbox.pst")).Should().Be("copy");
    }

    [Fact]
    public async Task Mirror_Should_RefuseAnEmptySource_WhenTheDestinationHasFiles()
    {
        _store
            .Folder(Source)
            .File(In(Destination, "precious.txt"), "p");

        SyncJob job = GivenJob(SyncMode.Mirror);

        Result<SyncJobRun> result = await Handler().Handle(new RunSyncJob.Request(job.Id));

        result.Error.Should().Be(FileErrors.MirrorOfEmptySource);
        _store.Deleted.Should().BeEmpty();
    }

    [Fact]
    public async Task Run_Should_FailWithSourceUnavailable_WhenTheSourceIsMissing()
    {
        SyncJob job = GivenJob(SyncMode.Copy);

        Result<SyncJobRun> result = await Handler().Handle(new RunSyncJob.Request(job.Id));

        result.Error.Should().Be(FileErrors.SourceUnavailable);
    }

    [Fact]
    public async Task Run_Should_RefuseADestinationWhoseParentIsMissing()
    {
        _store.File(In(Source, "a.txt"), "a");

        var job = SyncJob.Create(
            UserId,
            "Offline",
            Source,
            In(FakeFileStore.Root("unmounted"), "Backups", "Photos"),
            SyncMode.Copy,
            FileComparison.SizeAndTime);
        _repository.GetByIdAsync(job.Id, Arg.Any<CancellationToken>()).Returns(job);

        Result<SyncJobRun> result = await Handler().Handle(new RunSyncJob.Request(job.Id));

        result.Error.Should().Be(FileErrors.FolderUnavailable);
        _store.Copied.Should().BeEmpty();
    }

    [Fact]
    public async Task Run_Should_RefuseAnotherUsersJob()
    {
        _store.File(In(Source, "a.txt"), "a");

        SyncJob job = GivenJob(SyncMode.Copy, Guid.NewGuid());

        Result<SyncJobRun> result = await Handler().Handle(new RunSyncJob.Request(job.Id));

        result.Error.Should().Be(AuthenticationErrors.InvalidPermissions);
    }

    [Fact]
    public async Task Create_Should_RefuseNestedFolders_AndBlankNames()
    {
        var handler = new CreateSyncJob(_repository, _unitOfWork, _loggedInUser, _store);

        Result<SyncJob> nested = await handler.Handle(new CreateSyncJob.Request(
            "Backup", Source, In(Source, "backup"), SyncMode.Copy, FileComparison.SizeAndTime));
        Result<SyncJob> blank = await handler.Handle(new CreateSyncJob.Request(
            " ", Source, Destination, SyncMode.Copy, FileComparison.SizeAndTime));

        nested.Error.Should().Be(FileErrors.SameOrNested);
        blank.Error.Should().Be(SyncJobErrors.NameRequired);
        _repository.DidNotReceive().Insert(Arg.Any<SyncJob>());
    }

    [Fact]
    public async Task Create_Should_StoreNormalizedPaths()
    {
        var handler = new CreateSyncJob(_repository, _unitOfWork, _loggedInUser, _store);

        Result<SyncJob> result = await handler.Handle(new CreateSyncJob.Request(
            " Backup ", Source + Path.DirectorySeparatorChar, Destination, SyncMode.Mirror, FileComparison.Checksum));

        result.Value.Name.Should().Be("Backup");
        result.Value.SourcePath.Should().Be(Source);
        _repository.Received(1).Insert(result.Value);
    }

    [Fact]
    public async Task Mirror_Should_LeaveDeletionsForAManualRun_WhenUnattended()
    {
        _store
            .File(In(Source, "a.txt"), "new")
            .File(In(Destination, "extra.txt"), "keep me");

        SyncJob job = GivenJob(SyncMode.Mirror);

        Result<SyncJobRun> result = await Handler().Handle(new RunSyncJob.Request(job.Id, Unattended: true));

        result.Value.Copied.Should().Be(1);
        result.Value.Deleted.Should().Be(0);
        result.Value.DeletionsLeft.Should().Be(1);
        _store.Has(In(Destination, "extra.txt")).Should().BeTrue();
        job.LastRunOnUtc.Should().Be(FakeFileStore.Noon);
    }

    [Fact]
    public async Task Run_Should_RefuseAJob_ThatIsAlreadyRunning()
    {
        _store.File(In(Source, "a.txt"), "a");

        SyncJob job = GivenJob(SyncMode.Copy);

        var gate = new TaskCompletionSource();
        var slowStore = new BlockingFileStore(_store, gate.Task);
        var first = new RunSyncJob(_repository, _driveRepository, _connector, _unitOfWork, _loggedInUser, slowStore, _clock, NullLogger<RunSyncJob>.Instance);

        Task<Result<SyncJobRun>> running = Task.Run(() => first.Handle(new RunSyncJob.Request(job.Id)));

        await slowStore.Entered;

        Result<SyncJobRun> second = await Handler().Handle(new RunSyncJob.Request(job.Id));

        gate.SetResult();
        Result<SyncJobRun> firstResult = await running;

        second.Error.Should().Be(SyncJobErrors.AlreadyRunning);
        firstResult.IsSuccess.Should().BeTrue();

        Result<SyncJobRun> afterwards = await Handler().Handle(new RunSyncJob.Request(job.Id));
        afterwards.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Run_Should_ReportFolderUnavailable_WhenTheDestinationCannotBeCreated()
    {
        _store.File(In(Source, "a.txt"), "a");
        _store.RefuseNewFolders = true;

        SyncJob job = GivenJob(SyncMode.Copy);

        Result<SyncJobRun> result = await Handler().Handle(new RunSyncJob.Request(job.Id));

        result.Error.Should().Be(FileErrors.FolderUnavailable);
        _store.Copied.Should().BeEmpty();
    }

    [Fact]
    public async Task Delete_Should_RefuseAJob_ThatIsRunning()
    {
        _store.File(In(Source, "a.txt"), "a");

        SyncJob job = GivenJob(SyncMode.Copy);

        var gate = new TaskCompletionSource();
        var slowStore = new BlockingFileStore(_store, gate.Task);
        var runner = new RunSyncJob(_repository, _driveRepository, _connector, _unitOfWork, _loggedInUser, slowStore, _clock, NullLogger<RunSyncJob>.Instance);

        Task<Result<SyncJobRun>> running = Task.Run(() => runner.Handle(new RunSyncJob.Request(job.Id)));

        await slowStore.Entered;

        var delete = new DeleteSyncJob(_repository, _unitOfWork, _loggedInUser);
        Result whileRunning = await delete.Handle(new DeleteSyncJob.Request(job.Id));

        gate.SetResult();
        await running;

        whileRunning.Error.Should().Be(SyncJobErrors.AlreadyRunning);
        _repository.DidNotReceive().Remove(job);

        Result afterwards = await delete.Handle(new DeleteSyncJob.Request(job.Id));
        afterwards.IsSuccess.Should().BeTrue();
    }
}
