using FluentAssertions;
using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Connector;
using Helix.Application.Abstractions.Data;
using Helix.Application.Abstractions.Time;
using Helix.Application.Features.Schedules.Commands;
using Helix.Application.Features.Schedules.Contracts;
using Helix.Domain.DriveGroups;
using Helix.Domain.Drives;
using Helix.Domain.Schedules;
using Helix.Domain.SyncJobs;
using Helix.Domain.Users;
using NSubstitute;

namespace Application.UnitTests.Features.Schedules.Commands;

public class ScheduleTests
{
    private static readonly Guid UserId = Guid.NewGuid();

    private static readonly DateTime MondayMorning = new(2026, 10, 5, 6, 0, 0, DateTimeKind.Utc);

    private static readonly TimeZoneInfo Brussels = TimeZoneInfo.CreateCustomTimeZone(
        "Test/Plus2", TimeSpan.FromHours(2), "Plus two", "Plus two");

    private static readonly TimeSpan Grace = RunDueSchedules.Grace;

    private readonly IScheduleRepository _scheduleRepositoryMock;
    private readonly IDriveGroupRepository _driveGroupRepositoryMock;
    private readonly IDriveRepository _driveRepositoryMock;
    private readonly ISyncJobRepository _syncJobRepositoryMock;
    private readonly IUnitOfWork _unitOfWorkMock;
    private readonly ILoggedInUser _loggedInUserMock;
    private readonly INasConnector _nasConnectorMock;
    private readonly IDriveMonitor _driveMonitorMock;
    private readonly INetworkLocation _networkLocationMock;
    private readonly IDateTimeProvider _dateTimeProviderMock;
    private readonly ILocalTimeZone _localTimeZoneMock;

    private readonly Drive _media;
    private readonly Drive _backups;

    public ScheduleTests()
    {
        _scheduleRepositoryMock = Substitute.For<IScheduleRepository>();
        _driveGroupRepositoryMock = Substitute.For<IDriveGroupRepository>();
        _driveRepositoryMock = Substitute.For<IDriveRepository>();
        _syncJobRepositoryMock = Substitute.For<ISyncJobRepository>();
        _unitOfWorkMock = Substitute.For<IUnitOfWork>();
        _loggedInUserMock = Substitute.For<ILoggedInUser>();
        _nasConnectorMock = Substitute.For<INasConnector>();
        _driveMonitorMock = Substitute.For<IDriveMonitor>();
        _networkLocationMock = Substitute.For<INetworkLocation>();
        _dateTimeProviderMock = Substitute.For<IDateTimeProvider>();
        _localTimeZoneMock = Substitute.For<ILocalTimeZone>();

        _loggedInUserMock.UserId.Returns(UserId);
        _loggedInUserMock.IsLoggedIn.Returns(true);

        _localTimeZoneMock.Current.Returns(Brussels);

        _media = Drive.Create(UserId, "Z", "192.168.0.1", "Media Vault", "Username", "Password");
        _backups = Drive.Create(UserId, "Y", "192.168.0.1", "Backups", "Username", "Password");

        _driveRepositoryMock.GetAsync(UserId, Arg.Any<CancellationToken>()).Returns([_media, _backups]);

        _nasConnectorMock.GetConnectedLetters().Returns([]);
        _nasConnectorMock.ConnectAsync(Arg.Any<Drive>(), Arg.Any<CancellationToken>()).Returns(Result.Success());
        _nasConnectorMock.DisconnectAsync(Arg.Any<Drive>(), Arg.Any<CancellationToken>()).Returns(Result.Success());
    }

    private static Schedule GivenSchedule(
        string time,
        ScheduleDays days = ScheduleDays.Weekdays,
        ScheduleAction action = ScheduleAction.Connect,
        Guid? groupId = null,
        DateTime? createdOnUtc = null)
    {
        var schedule = Schedule.Create(UserId, groupId, action, TimeOnly.Parse(time), days);

        schedule.CreatedOnUtc = createdOnUtc ?? MondayMorning.AddDays(-7);
        schedule.ModifiedOnUtc = schedule.CreatedOnUtc;

        return schedule;
    }

    private RunDueSchedules Run(DateTime utcNow, params Schedule[] schedules)
    {
        _dateTimeProviderMock.UtcNow.Returns(utcNow);
        _scheduleRepositoryMock.GetAsync(UserId, Arg.Any<CancellationToken>()).Returns([.. schedules]);

        return new RunDueSchedules(
            _scheduleRepositoryMock,
            _driveGroupRepositoryMock,
            _driveRepositoryMock,
            _syncJobRepositoryMock,
            _unitOfWorkMock,
            _loggedInUserMock,
            _nasConnectorMock,
            _driveMonitorMock,
            _networkLocationMock,
            _dateTimeProviderMock,
            _localTimeZoneMock);
    }

    [Fact]
    public void DueOccurrence_Should_BeTheLocalTime_OnceItHasPassed()
    {
        Schedule schedule = GivenSchedule("08:00");

        DateTime? due = schedule.DueOccurrence(MondayMorning.AddMinutes(1), Brussels, Grace);

        due.Should().Be(MondayMorning);
    }

    [Fact]
    public void DueOccurrence_Should_BeNothing_BeforeTheTime()
    {
        Schedule schedule = GivenSchedule("08:00");

        schedule.DueOccurrence(MondayMorning.AddMinutes(-1), Brussels, Grace).Should().BeNull();
    }

    [Fact]
    public void DueOccurrence_Should_BeNothing_OnceTheGraceHasPassed()
    {
        Schedule schedule = GivenSchedule("08:00");

        schedule.DueOccurrence(MondayMorning + Grace + TimeSpan.FromMinutes(1), Brussels, Grace).Should().BeNull();
    }

    [Fact]
    public void DueOccurrence_Should_BeNothing_OnADayThatIsNotSelected()
    {
        Schedule schedule = GivenSchedule("08:00", ScheduleDays.Weekend);

        schedule.DueOccurrence(MondayMorning.AddMinutes(1), Brussels, Grace).Should().BeNull();
    }

    [Fact]
    public void DueOccurrence_Should_BeNothing_OnceItHasRun()
    {
        Schedule schedule = GivenSchedule("08:00");

        schedule.MarkRun(MondayMorning);

        schedule.DueOccurrence(MondayMorning.AddMinutes(2), Brussels, Grace).Should().BeNull();
    }

    [Fact]
    public void DueOccurrence_Should_BeNothing_ForATimeThatHadPassedWhenTheScheduleWasSaved()
    {
        Schedule schedule = GivenSchedule("08:00", createdOnUtc: MondayMorning.AddMinutes(3));

        schedule.DueOccurrence(MondayMorning.AddMinutes(4), Brussels, Grace).Should().BeNull();
    }

    [Fact]
    public void DueOccurrence_Should_BeNothing_WhenDisabled()
    {
        Schedule schedule = GivenSchedule("08:00");

        schedule.Update(null, ScheduleAction.Connect, TimeOnly.Parse("08:00"), ScheduleDays.Weekdays, isEnabled: false);

        schedule.DueOccurrence(MondayMorning.AddMinutes(1), Brussels, Grace).Should().BeNull();
    }

    private static readonly TimeZoneInfo CentralEurope = TimeZoneInfo.CreateCustomTimeZone(
        "Test/CET",
        TimeSpan.FromHours(1),
        "CET",
        "CET",
        "CEST",
        [
            TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
                DateTime.MinValue.Date,
                DateTime.MaxValue.Date,
                TimeSpan.FromHours(1),
                TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 2, 0, 0), 3, 5, DayOfWeek.Sunday),
                TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 3, 0, 0), 10, 5, DayOfWeek.Sunday)),
        ]);

    // 02:30 happens twice on 25 October 2026 in Central Europe: 00:30Z in summer time, 01:30Z after.
    private static readonly DateTime FirstHalfPastTwo = new(2026, 10, 25, 0, 30, 0, DateTimeKind.Utc);

    [Fact]
    public void DueOccurrence_Should_BeTheFirstPass_OfATimeTheClocksRepeat()
    {
        Schedule schedule = GivenSchedule("02:30", ScheduleDays.Sunday);

        schedule.DueOccurrence(FirstHalfPastTwo.AddMinutes(1), CentralEurope, Grace).Should().Be(FirstHalfPastTwo);
    }

    [Fact]
    public void DueOccurrence_Should_StillBeDue_WhenTheClocksGoBackJustAfterIt()
    {
        Schedule schedule = GivenSchedule("02:55", ScheduleDays.Sunday);

        DateTime fiveToThree = FirstHalfPastTwo.AddMinutes(25);
        DateTime secondPassAtTwoPastTwo = fiveToThree.AddMinutes(7);

        schedule.DueOccurrence(secondPassAtTwoPastTwo, CentralEurope, Grace).Should().Be(fiveToThree);
    }

    [Fact]
    public void DueOccurrence_Should_BeNothing_InTheFirstPass_BeforeTheTime()
    {
        Schedule schedule = GivenSchedule("02:55", ScheduleDays.Sunday);

        schedule.DueOccurrence(FirstHalfPastTwo, CentralEurope, Grace).Should().BeNull();
    }

    [Fact]
    public void DueOccurrence_Should_BeNothing_WhenSavedAfterTheFirstPass_OfATimeTheClocksRepeat()
    {
        Schedule schedule = GivenSchedule("02:30", ScheduleDays.Sunday, createdOnUtc: FirstHalfPastTwo.AddMinutes(10));

        schedule.DueOccurrence(FirstHalfPastTwo.AddMinutes(11), CentralEurope, Grace).Should().BeNull();
    }

    // 02:00 to 03:00 never happens on 29 March 2026 in Central Europe; the gap ends at 01:00Z.
    private static readonly DateTime EndOfSpringGap = new(2026, 3, 29, 1, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void DueOccurrence_Should_BeTheEndOfTheGap_ForATimeTheClocksSkip()
    {
        Schedule schedule = GivenSchedule("02:45", ScheduleDays.Sunday, createdOnUtc: EndOfSpringGap.AddDays(-7));

        schedule.DueOccurrence(EndOfSpringGap.AddMinutes(1), CentralEurope, Grace).Should().Be(EndOfSpringGap);
    }

    [Fact]
    public void DueOccurrence_Should_BeNothing_WhenSavedAfterTheGap_ThatSkippedIt()
    {
        Schedule schedule = GivenSchedule("02:45", ScheduleDays.Sunday, createdOnUtc: EndOfSpringGap.AddMinutes(5));

        schedule.DueOccurrence(EndOfSpringGap.AddMinutes(6), CentralEurope, Grace).Should().BeNull();
    }

    [Fact]
    public void DueOccurrence_Should_FollowTheLocalDate_AcrossMidnight()
    {
        Schedule schedule = GivenSchedule("00:30", ScheduleDays.Monday);

        DateTime mondayHalfPastMidnightLocal = new(2026, 10, 4, 22, 30, 0, DateTimeKind.Utc);

        schedule.DueOccurrence(mondayHalfPastMidnightLocal.AddMinutes(1), Brussels, Grace)
            .Should().Be(mondayHalfPastMidnightLocal);
    }

    [Fact]
    public void NextOccurrence_Should_BeLaterToday_BeforeTheTime()
    {
        Schedule schedule = GivenSchedule("08:00");

        schedule.NextOccurrence(MondayMorning.AddMinutes(-1), Brussels).Should().Be(MondayMorning);
    }

    [Fact]
    public void NextOccurrence_Should_BeTheNextSelectedDay_OnceTheTimeHasPassed()
    {
        Schedule schedule = GivenSchedule("08:00");

        schedule.NextOccurrence(MondayMorning, Brussels).Should().Be(MondayMorning.AddDays(1));
    }

    [Fact]
    public void NextOccurrence_Should_SkipDaysThatAreNotSelected()
    {
        Schedule schedule = GivenSchedule("08:00", ScheduleDays.Weekend);

        schedule.NextOccurrence(MondayMorning, Brussels).Should().Be(MondayMorning.AddDays(5));
    }

    [Fact]
    public void NextOccurrence_Should_BeNextWeek_ForASingleDayWhoseTimeHasPassed()
    {
        Schedule schedule = GivenSchedule("08:00", ScheduleDays.Monday);

        schedule.NextOccurrence(MondayMorning.AddHours(1), Brussels).Should().Be(MondayMorning.AddDays(7));
    }

    [Fact]
    public void NextOccurrence_Should_BeNothing_WithoutDays()
    {
        Schedule schedule = GivenSchedule("08:00", ScheduleDays.None);

        schedule.NextOccurrence(MondayMorning, Brussels).Should().BeNull();
    }

    [Fact]
    public void NextOccurrence_Should_BeNextWeek_DuringTheSecondPass_OfATimeTheClocksRepeat()
    {
        Schedule schedule = GivenSchedule("02:30", ScheduleDays.Sunday);

        DateTime secondPassAtQuarterPastTwo = FirstHalfPastTwo.AddMinutes(45);

        schedule.NextOccurrence(secondPassAtQuarterPastTwo, CentralEurope)
            .Should().Be(new DateTime(2026, 11, 1, 1, 30, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void NextOccurrence_Should_BeTheEndOfTheGap_ForATimeTheClocksSkip()
    {
        Schedule schedule = GivenSchedule("02:45", ScheduleDays.Sunday);

        schedule.NextOccurrence(EndOfSpringGap.AddHours(-2), CentralEurope).Should().Be(EndOfSpringGap);
    }

    [Fact]
    public async Task Run_Should_ConnectEveryDrive_AndStampTheSchedule()
    {
        Schedule schedule = GivenSchedule("08:00");

        Result<List<ScheduleRun>> result = await Run(MondayMorning.AddMinutes(1), schedule).Handle();

        result.Value.Should().ContainSingle().Which.Outcome.IsSuccess.Should().BeTrue();
        schedule.LastRunOnUtc.Should().Be(MondayMorning);

        await _nasConnectorMock.Received(1).ConnectAsync(_media, Arg.Any<CancellationToken>());
        await _nasConnectorMock.Received(1).ConnectAsync(_backups, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Run_Should_DisconnectOnlyTheGroupsDrives()
    {
        DriveGroup group = DriveGroup.Create(UserId, "Office", [_backups.Id]);
        _driveGroupRepositoryMock.GetAsNoTrackingAsync(UserId, Arg.Any<CancellationToken>()).Returns([group]);

        _nasConnectorMock.GetConnectedLetters().Returns(["Z", "Y"]);
        _nasConnectorMock.IsMountedFrom(Arg.Any<Drive>()).Returns(true);

        Schedule schedule = GivenSchedule("08:00", action: ScheduleAction.Disconnect, groupId: group.Id);

        Result<List<ScheduleRun>> result = await Run(MondayMorning.AddMinutes(1), schedule).Handle();

        ScheduleRun run = result.Value.Should().ContainSingle().Subject;
        run.GroupName.Should().Be("Office");
        run.DriveIds.Should().Equal(_backups.Id);

        await _nasConnectorMock.Received(1).DisconnectAsync(_backups, Arg.Any<CancellationToken>());
        await _nasConnectorMock.DidNotReceive().DisconnectAsync(_media, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Run_Should_Fail_WhenTheGroupHasNoDrivesLeft()
    {
        DriveGroup group = DriveGroup.Create(UserId, "Office", [Guid.NewGuid()]);
        _driveGroupRepositoryMock.GetAsNoTrackingAsync(UserId, Arg.Any<CancellationToken>()).Returns([group]);

        Schedule schedule = GivenSchedule("08:00", groupId: group.Id);

        Result<List<ScheduleRun>> result = await Run(MondayMorning.AddMinutes(1), schedule).Handle();

        ScheduleRun run = result.Value.Should().ContainSingle().Subject;
        run.GroupName.Should().Be("Office");
        run.Outcome.IsFailure.Should().BeTrue();
        run.Outcome.Error.Code.Should().Be("DriveGroup.NoMembers");
        await _nasConnectorMock.DidNotReceive().ConnectAsync(Arg.Any<Drive>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Run_Should_LeaveADrivePinnedElsewhere_Alone()
    {
        _media.PinToNetwork("gateway:home", "Home");
        _networkLocationMock.GetCurrentAsync(Arg.Any<CancellationToken>())
            .Returns(new NetworkLocation("gateway:cafe", "Cafe"));

        Schedule schedule = GivenSchedule("08:00");

        await Run(MondayMorning.AddMinutes(1), schedule).Handle();

        await _nasConnectorMock.DidNotReceive().ConnectAsync(_media, Arg.Any<CancellationToken>());
        await _nasConnectorMock.Received(1).ConnectAsync(_backups, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Run_Should_DoNothing_WhenNothingIsDue()
    {
        Schedule schedule = GivenSchedule("09:00");

        Result<List<ScheduleRun>> result = await Run(MondayMorning.AddMinutes(1), schedule).Handle();

        result.Value.Should().BeEmpty();
        await _unitOfWorkMock.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _nasConnectorMock.DidNotReceive().ConnectAsync(Arg.Any<Drive>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_Should_Refuse_AScheduleWithNoDays()
    {
        var create = new CreateSchedule(
            _scheduleRepositoryMock,
            _driveGroupRepositoryMock,
            _syncJobRepositoryMock,
            _unitOfWorkMock,
            _loggedInUserMock);

        Result<Schedule> result = await create.Handle(
            new CreateSchedule.Request(null, ScheduleAction.Connect, TimeOnly.Parse("08:00"), ScheduleDays.None));

        result.Error.Should().Be(ScheduleErrors.NoDaysSelected);
    }

    [Fact]
    public async Task Create_Should_Refuse_AGroupThatIsNotTheUsers()
    {
        DriveGroup someoneElses = DriveGroup.Create(Guid.NewGuid(), "Theirs", [Guid.NewGuid()]);
        _driveGroupRepositoryMock.GetByIdAsNoTrackingAsync(someoneElses.Id, Arg.Any<CancellationToken>())
            .Returns(someoneElses);

        var create = new CreateSchedule(
            _scheduleRepositoryMock,
            _driveGroupRepositoryMock,
            _syncJobRepositoryMock,
            _unitOfWorkMock,
            _loggedInUserMock);

        Result<Schedule> result = await create.Handle(
            new CreateSchedule.Request(someoneElses.Id, ScheduleAction.Connect, TimeOnly.Parse("08:00"), ScheduleDays.Weekdays));

        result.Error.Should().Be(DriveGroupErrors.NotFound(someoneElses.Id));
    }

    private RunSchedule RunNow(Schedule schedule)
    {
        _dateTimeProviderMock.UtcNow.Returns(MondayMorning.AddHours(3));
        _scheduleRepositoryMock.GetByIdAsync(schedule.Id, Arg.Any<CancellationToken>()).Returns(schedule);

        return new RunSchedule(
            _scheduleRepositoryMock,
            _driveGroupRepositoryMock,
            _driveRepositoryMock,
            _syncJobRepositoryMock,
            _unitOfWorkMock,
            _loggedInUserMock,
            _nasConnectorMock,
            _driveMonitorMock,
            _networkLocationMock,
            _dateTimeProviderMock);
    }

    [Fact]
    public async Task RunNow_Should_RunTheSchedule_WithoutStampingIt()
    {
        Schedule schedule = GivenSchedule("08:00");

        Result<ScheduleRun> result = await RunNow(schedule).Handle(new RunSchedule.Request(schedule.Id));

        result.Value.Outcome.IsSuccess.Should().BeTrue();
        schedule.LastRunOnUtc.Should().BeNull();

        await _nasConnectorMock.Received(1).ConnectAsync(_media, Arg.Any<CancellationToken>());
        await _nasConnectorMock.Received(1).ConnectAsync(_backups, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RunNow_Should_RunOnlyTheGroup_ItNames()
    {
        DriveGroup group = DriveGroup.Create(UserId, "Office", [_backups.Id]);
        _driveGroupRepositoryMock.GetAsNoTrackingAsync(UserId, Arg.Any<CancellationToken>()).Returns([group]);

        Schedule schedule = GivenSchedule("08:00", groupId: group.Id);

        Result<ScheduleRun> result = await RunNow(schedule).Handle(new RunSchedule.Request(schedule.Id));

        result.Value.GroupName.Should().Be("Office");
        result.Value.DriveIds.Should().Equal(_backups.Id);

        await _nasConnectorMock.DidNotReceive().ConnectAsync(_media, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RunNow_Should_Fail_ForSomeoneElsesSchedule()
    {
        var theirs = Schedule.Create(Guid.NewGuid(), null, ScheduleAction.Connect, TimeOnly.Parse("08:00"), ScheduleDays.Weekdays);

        Result<ScheduleRun> result = await RunNow(theirs).Handle(new RunSchedule.Request(theirs.Id));

        result.Error.Should().Be(AuthenticationErrors.InvalidPermissions);
        await _nasConnectorMock.DidNotReceiveWithAnyArgs().ConnectAsync(default!, default);
    }

    private SyncJob GivenSyncJob(Guid? userId = null)
    {
        var job = SyncJob.Create(userId ?? UserId, "Photos", @"C:\Photos", @"Z:\Photos", SyncMode.Mirror, FileComparison.SizeAndTime);

        _syncJobRepositoryMock.GetByIdAsync(job.Id, Arg.Any<CancellationToken>()).Returns(job);
        _syncJobRepositoryMock.GetAsNoTrackingAsync(UserId, Arg.Any<CancellationToken>()).Returns([job]);

        return job;
    }

    [Fact]
    public async Task Due_SyncJobSchedule_Should_NameTheJob_AndTouchNoDrive()
    {
        SyncJob job = GivenSyncJob();
        var schedule = Schedule.Create(UserId, null, ScheduleAction.RunSyncJob, TimeOnly.Parse("08:00"), ScheduleDays.Weekdays, job.Id);
        schedule.CreatedOnUtc = MondayMorning.AddDays(-7);
        schedule.ModifiedOnUtc = schedule.CreatedOnUtc;

        Result<List<ScheduleRun>> result = await Run(MondayMorning.AddMinutes(1), schedule).Handle();

        ScheduleRun run = result.Value.Should().ContainSingle().Subject;
        run.StartsSyncJob.Should().BeTrue();
        run.SyncJobId.Should().Be(job.Id);
        run.SyncJobName.Should().Be("Photos");
        run.DriveIds.Should().BeEmpty();
        schedule.LastRunOnUtc.Should().Be(MondayMorning);

        await _nasConnectorMock.DidNotReceiveWithAnyArgs().ConnectAsync(default!, default);
        await _nasConnectorMock.DidNotReceiveWithAnyArgs().DisconnectAsync(default!, default);
    }

    [Fact]
    public async Task RunNow_SyncJobSchedule_Should_Fail_WhenTheJobIsGone()
    {
        var schedule = Schedule.Create(UserId, null, ScheduleAction.RunSyncJob, TimeOnly.Parse("08:00"), ScheduleDays.Weekdays, Guid.NewGuid());
        _syncJobRepositoryMock.GetAsNoTrackingAsync(UserId, Arg.Any<CancellationToken>()).Returns([]);

        Result<ScheduleRun> result = await RunNow(schedule).Handle(new RunSchedule.Request(schedule.Id));

        result.Value.StartsSyncJob.Should().BeFalse();
        result.Value.Outcome.Error.Code.Should().Be("SyncJob.NotFound");
    }

    [Fact]
    public void SyncJobSchedule_Should_DropAnyGroup()
    {
        var schedule = Schedule.Create(UserId, Guid.NewGuid(), ScheduleAction.RunSyncJob, TimeOnly.Parse("08:00"), ScheduleDays.Weekdays, Guid.NewGuid());

        schedule.DriveGroupId.Should().BeNull();

        schedule.Update(Guid.NewGuid(), ScheduleAction.Connect, TimeOnly.Parse("08:00"), ScheduleDays.Weekdays, true, Guid.NewGuid());

        schedule.SyncJobId.Should().BeNull();
        schedule.DriveGroupId.Should().NotBeNull();
    }

    [Fact]
    public async Task Create_Should_Refuse_ASyncJobSchedule_WithoutAJob()
    {
        var create = new CreateSchedule(
            _scheduleRepositoryMock,
            _driveGroupRepositoryMock,
            _syncJobRepositoryMock,
            _unitOfWorkMock,
            _loggedInUserMock);

        Result<Schedule> result = await create.Handle(
            new CreateSchedule.Request(null, ScheduleAction.RunSyncJob, TimeOnly.Parse("08:00"), ScheduleDays.Weekdays));

        result.Error.Should().Be(ScheduleErrors.SyncJobRequired);
    }

    [Fact]
    public async Task Create_Should_Refuse_ASyncJobThatIsNotTheUsers()
    {
        SyncJob theirs = GivenSyncJob(Guid.NewGuid());

        var create = new CreateSchedule(
            _scheduleRepositoryMock,
            _driveGroupRepositoryMock,
            _syncJobRepositoryMock,
            _unitOfWorkMock,
            _loggedInUserMock);

        Result<Schedule> result = await create.Handle(
            new CreateSchedule.Request(null, ScheduleAction.RunSyncJob, TimeOnly.Parse("08:00"), ScheduleDays.Weekdays, theirs.Id));

        result.Error.Should().Be(SyncJobErrors.NotFound(theirs.Id));
        _scheduleRepositoryMock.DidNotReceiveWithAnyArgs().Insert(default!);
    }

    [Fact]
    public async Task Create_Should_SaveASyncJobSchedule()
    {
        SyncJob job = GivenSyncJob();

        var create = new CreateSchedule(
            _scheduleRepositoryMock,
            _driveGroupRepositoryMock,
            _syncJobRepositoryMock,
            _unitOfWorkMock,
            _loggedInUserMock);

        Result<Schedule> result = await create.Handle(
            new CreateSchedule.Request(null, ScheduleAction.RunSyncJob, TimeOnly.Parse("02:00"), ScheduleDays.Everyday, job.Id));

        result.Value.SyncJobId.Should().Be(job.Id);
        result.Value.RunsSyncJob.Should().BeTrue();
        _scheduleRepositoryMock.Received(1).Insert(result.Value);
    }
}
