using FluentAssertions;
using Helix.Application.Core.Schedules;
using Helix.Domain.Schedules;

namespace Application.UnitTests.Core.Schedules;

public class ScheduleClashesTests
{
    private static readonly Guid UserId = Guid.NewGuid();

    private static readonly Guid Office = Guid.NewGuid();
    private static readonly Guid Media = Guid.NewGuid();
    private static readonly Guid Backups = Guid.NewGuid();

    private static readonly Guid SharedDrive = Guid.NewGuid();

    private static readonly Dictionary<Guid, IReadOnlyCollection<Guid>> Members = new()
    {
        [Office] = [SharedDrive, Guid.NewGuid()],
        [Media] = [SharedDrive],
        [Backups] = [Guid.NewGuid()],
    };

    private static Schedule Existing(
        string time = "07:00",
        ScheduleAction action = ScheduleAction.Disconnect,
        ScheduleDays days = ScheduleDays.Weekdays,
        Guid? groupId = null) =>
        Schedule.Create(UserId, groupId, action, TimeOnly.Parse(time), days);

    private static IReadOnlyList<Schedule> Find(
        Schedule existing,
        string time = "07:00",
        ScheduleAction action = ScheduleAction.Connect,
        ScheduleDays days = ScheduleDays.Weekdays,
        Guid? groupId = null,
        Guid? exceptId = null) =>
        ScheduleClashes.Find([existing], exceptId, groupId, action, TimeOnly.Parse(time), days, Members);

    [Fact]
    public void Find_Should_Report_TheOppositeAction_AtTheSameTime_OnASharedDay()
    {
        Schedule existing = Existing();

        Find(existing, days: ScheduleDays.Monday).Should().ContainSingle().Which.Should().Be(existing);
    }

    [Fact]
    public void Find_Should_IgnoreTheSameAction()
    {
        Find(Existing(action: ScheduleAction.Connect)).Should().BeEmpty();
    }

    [Fact]
    public void Find_Should_IgnoreAnotherTime()
    {
        Find(Existing(time: "07:01")).Should().BeEmpty();
    }

    [Fact]
    public void Find_Should_IgnoreSeconds()
    {
        Find(Existing(), time: "07:00:45").Should().ContainSingle();
    }

    [Fact]
    public void Find_Should_IgnoreDaysThatDoNotOverlap()
    {
        Find(Existing(), days: ScheduleDays.Weekend).Should().BeEmpty();
    }

    [Fact]
    public void Find_Should_IgnoreADisabledSchedule()
    {
        Schedule existing = Existing();
        existing.Update(null, existing.Action, existing.TimeOfDay, existing.Days, isEnabled: false);

        Find(existing).Should().BeEmpty();
    }

    [Fact]
    public void Find_Should_IgnoreTheScheduleBeingEdited()
    {
        Schedule existing = Existing();

        Find(existing, exceptId: existing.Id).Should().BeEmpty();
    }

    [Fact]
    public void Find_Should_Report_EveryDrive_AgainstAGroup()
    {
        Find(Existing(), groupId: Office).Should().ContainSingle();
        Find(Existing(groupId: Office)).Should().ContainSingle();
    }

    [Fact]
    public void Find_Should_Report_GroupsThatShareADrive()
    {
        Find(Existing(groupId: Office), groupId: Media).Should().ContainSingle();
    }

    [Fact]
    public void Find_Should_IgnoreGroupsWithNoDriveInCommon()
    {
        Find(Existing(groupId: Office), groupId: Backups).Should().BeEmpty();
    }

    [Fact]
    public void Find_Should_NeverReport_ASyncJobSchedule()
    {
        var syncJob = Schedule.Create(UserId, null, ScheduleAction.RunSyncJob, TimeOnly.Parse("07:00"), ScheduleDays.Weekdays, Guid.NewGuid());

        Find(syncJob).Should().BeEmpty();
        Find(Existing(), action: ScheduleAction.RunSyncJob).Should().BeEmpty();
    }
}
