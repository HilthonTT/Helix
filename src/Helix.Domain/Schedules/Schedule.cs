namespace Helix.Domain.Schedules;

public sealed class Schedule : Entity, IAuditable
{
    private Schedule(
        Guid id,
        Guid userId,
        Guid? driveGroupId,
        ScheduleAction action,
        TimeOnly timeOfDay,
        ScheduleDays days,
        Guid? syncJobId)
        : base(id)
    {
        Ensure.NotNullOrEmpty(id, nameof(id));
        Ensure.NotNullOrEmpty(userId, nameof(userId));

        UserId = userId;
        Action = action;
        Target(driveGroupId, syncJobId);
        TimeOfDay = Truncate(timeOfDay);
        Days = days & ScheduleDays.Everyday;
        IsEnabled = true;

        DateTime utcNow = DateTime.UtcNow;

        CreatedOnUtc = utcNow;
        ModifiedOnUtc = utcNow;
    }

    private Schedule()
    {
    }

    public Guid UserId { get; private set; }

    public Guid? DriveGroupId { get; private set; }

    public Guid? SyncJobId { get; private set; }

    public ScheduleAction Action { get; private set; }

    public TimeOnly TimeOfDay { get; private set; }

    public ScheduleDays Days { get; private set; }

    public bool IsEnabled { get; private set; }

    public DateTime? LastRunOnUtc { get; private set; }

    public DateTime CreatedOnUtc { get; set; }

    public DateTime? ModifiedOnUtc { get; set; }

    public bool Disconnects => Action == ScheduleAction.Disconnect;

    public bool RunsSyncJob => Action == ScheduleAction.RunSyncJob;

    public static Schedule Create(
        Guid userId,
        Guid? driveGroupId,
        ScheduleAction action,
        TimeOnly timeOfDay,
        ScheduleDays days,
        Guid? syncJobId = null) =>
        new(Guid.CreateVersion7(), userId, driveGroupId, action, timeOfDay, days, syncJobId);

    public void Update(
        Guid? driveGroupId,
        ScheduleAction action,
        TimeOnly timeOfDay,
        ScheduleDays days,
        bool isEnabled,
        Guid? syncJobId = null)
    {
        Action = action;
        Target(driveGroupId, syncJobId);
        TimeOfDay = Truncate(timeOfDay);
        Days = days & ScheduleDays.Everyday;
        IsEnabled = isEnabled;
    }

    public void MarkRun(DateTime occurrenceUtc) => LastRunOnUtc = occurrenceUtc;

    public DateTime? DueOccurrence(DateTime utcNow, TimeZoneInfo zone, TimeSpan grace)
    {
        if (!IsEnabled || Days == ScheduleDays.None)
        {
            return null;
        }

        DateTime? occurrence = LatestOccurrence(utcNow, zone);
        if (occurrence is null)
        {
            return null;
        }

        DateTime since = ModifiedOnUtc ?? CreatedOnUtc;
        if (LastRunOnUtc > since)
        {
            since = LastRunOnUtc.Value;
        }

        if (occurrence <= since || utcNow - occurrence > grace)
        {
            return null;
        }

        return occurrence;
    }

    public DateTime? LatestOccurrence(DateTime utcNow, TimeZoneInfo zone)
    {
        DateTime utc = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
        DateTime localNow = DateTime.SpecifyKind(
            TimeZoneInfo.ConvertTimeFromUtc(utc, zone),
            DateTimeKind.Unspecified);

        for (int daysBack = 0; daysBack <= 7; daysBack++)
        {
            DateTime date = localNow.Date.AddDays(-daysBack);
            if (!Days.Includes(date.DayOfWeek))
            {
                continue;
            }

            DateTime local = date + TimeOfDay.ToTimeSpan();
            DateTime occurrence = ToUtc(local, zone);
            if (occurrence > utc)
            {
                continue;
            }

            return occurrence;
        }

        return null;
    }

    public DateTime? NextOccurrence(DateTime utcNow, TimeZoneInfo zone)
    {
        DateTime utc = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
        DateTime localNow = DateTime.SpecifyKind(
            TimeZoneInfo.ConvertTimeFromUtc(utc, zone),
            DateTimeKind.Unspecified);

        for (int daysAhead = 0; daysAhead <= 7; daysAhead++)
        {
            DateTime date = localNow.Date.AddDays(daysAhead);
            if (!Days.Includes(date.DayOfWeek))
            {
                continue;
            }

            DateTime local = date + TimeOfDay.ToTimeSpan();
            if (local <= localNow)
            {
                continue;
            }

            DateTime occurrence = ToUtc(local, zone);
            if (occurrence <= utc)
            {
                continue;
            }

            return occurrence;
        }

        return null;
    }

    private static DateTime ToUtc(DateTime local, TimeZoneInfo zone)
    {
        while (zone.IsInvalidTime(local))
        {
            local = local.AddMinutes(1);
        }

        if (zone.IsAmbiguousTime(local))
        {
            TimeSpan offset = zone.GetAmbiguousTimeOffsets(local).Max();

            return DateTime.SpecifyKind(local - offset, DateTimeKind.Utc);
        }

        return TimeZoneInfo.ConvertTimeToUtc(local, zone);
    }

    private void Target(Guid? driveGroupId, Guid? syncJobId)
    {
        DriveGroupId = RunsSyncJob ? null : driveGroupId;
        SyncJobId = RunsSyncJob ? syncJobId : null;
    }

    private static TimeOnly Truncate(TimeOnly time) => new(time.Hour, time.Minute);
}
