using Helix.Domain.Schedules;

namespace Helix.Application.Core.Schedules;

public static class ScheduleClashes
{
    public static IReadOnlyList<Schedule> Find(
        IEnumerable<Schedule> schedules,
        Guid? exceptScheduleId,
        Guid? driveGroupId,
        ScheduleAction action,
        TimeOnly timeOfDay,
        ScheduleDays days,
        IReadOnlyDictionary<Guid, IReadOnlyCollection<Guid>> groupMembers)
    {
        if (action == ScheduleAction.RunSyncJob)
        {
            return [];
        }

        var minute = new TimeOnly(timeOfDay.Hour, timeOfDay.Minute);
        ScheduleDays selected = days & ScheduleDays.Everyday;

        return
        [
            .. schedules.Where(schedule =>
                schedule.Id != exceptScheduleId &&
                schedule.IsEnabled &&
                !schedule.RunsSyncJob &&
                schedule.Action != action &&
                schedule.TimeOfDay == minute &&
                (schedule.Days & selected) != ScheduleDays.None &&
                TargetsOverlap(schedule.DriveGroupId, driveGroupId, groupMembers)),
        ];
    }

    private static bool TargetsOverlap(
        Guid? first,
        Guid? second,
        IReadOnlyDictionary<Guid, IReadOnlyCollection<Guid>> groupMembers)
    {
        if (first is null || second is null || first == second)
        {
            return true;
        }

        return groupMembers.TryGetValue(first.Value, out IReadOnlyCollection<Guid>? firstMembers) &&
            groupMembers.TryGetValue(second.Value, out IReadOnlyCollection<Guid>? secondMembers) &&
            firstMembers.Intersect(secondMembers).Any();
    }
}
