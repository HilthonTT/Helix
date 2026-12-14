using CommunityToolkit.Mvvm.ComponentModel;
using Helix.App.Resources.Languages;
using Helix.Domain.Schedules;

namespace Helix.App.Models;

internal sealed partial class ScheduleDisplay : ObservableObject
{
    private readonly Func<ScheduleDisplay, Task>? _onEnabledChanged;

    private readonly Schedule _schedule;

    private bool _quiet;

    public ScheduleDisplay(
        Schedule schedule,
        string? targetName,
        DateTime utcNow,
        TimeZoneInfo zone,
        Func<ScheduleDisplay, Task>? onEnabledChanged)
    {
        Id = schedule.Id;
        DriveGroupId = schedule.DriveGroupId;
        SyncJobId = schedule.SyncJobId;
        Action = schedule.Action;
        TimeOfDay = schedule.TimeOfDay;
        Days = schedule.Days;
        IsEnabled = schedule.IsEnabled;

        Title = ScheduleText.Title(schedule.Action, targetName);
        When = ScheduleText.When(schedule.Days, schedule.TimeOfDay);

        _schedule = schedule;

        Refresh(utcNow, zone);

        LastRan = schedule.LastRunOnUtc is DateTime lastRun
            ? ScheduleText.LastRan(lastRun, zone)
            : null;

        _onEnabledChanged = onEnabledChanged;
    }

    public Guid Id { get; }

    public Guid? DriveGroupId { get; }

    public Guid? SyncJobId { get; }

    public ScheduleAction Action { get; }

    public TimeOnly TimeOfDay { get; }

    public ScheduleDays Days { get; }

    public string Title { get; }

    public string When { get; }

    public string? LastRan { get; }

    public bool HasRun => LastRan is not null;

    public Schedule Schedule => _schedule;

    public string Status => IsEnabled
        ? NextRun ?? string.Empty
        : AppResources.SchedulePaused;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Status))]
    public partial bool IsEnabled { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Status))]
    public partial string? NextRun { get; private set; }

    [ObservableProperty]
    public partial bool IsRunning { get; set; }

    public void Refresh(DateTime utcNow, TimeZoneInfo zone)
    {
        NextRun = _schedule.NextOccurrence(utcNow, zone) is DateTime next
            ? ScheduleText.NextRun(next, utcNow, zone)
            : null;
    }

    public void SetEnabledQuietly(bool value)
    {
        _quiet = true;

        try
        {
            IsEnabled = value;
        }
        finally
        {
            _quiet = false;
        }
    }

    partial void OnIsEnabledChanged(bool value)
    {
        if (_onEnabledChanged is not null && !_quiet)
        {
            _ = _onEnabledChanged(this);
        }
    }
}
