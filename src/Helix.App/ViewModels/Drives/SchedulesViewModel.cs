using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Helix.App.Messaging.Schedules;
using Helix.App.Models;
using Helix.App.Services;
using Helix.App.Resources.Languages;
using Helix.Application.Abstractions.Connector;
using Helix.Application.Abstractions.Time;
using Helix.Application.Core.Schedules;
using Helix.Application.Features.DriveGroups.Queries;
using Helix.Application.Features.Drives.Queries;
using Helix.Application.Features.Schedules.Commands;
using Helix.Application.Features.Schedules.Queries;
using Helix.Application.Features.SyncJobs.Queries;
using Helix.Domain.DriveGroups;
using Helix.Domain.Drives;
using Helix.Domain.Schedules;
using Helix.Domain.SyncJobs;
using Microsoft.Extensions.Logging;
using System.Collections.ObjectModel;

namespace Helix.App.ViewModels.Drives;

internal sealed partial class SchedulesViewModel : BaseViewModel
{
    private static readonly TimeSpan DefaultTime = new(8, 0, 0);

    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(30);

    private Dictionary<Guid, string> _groupNames = [];

    private Dictionary<Guid, IReadOnlyCollection<Guid>> _groupMembers = [];

    private Dictionary<Guid, string> _syncJobNames = [];

    private List<ScheduleTargetOption> _driveTargets = [];

    private List<ScheduleTargetOption> _syncJobTargets = [];

    private IDispatcherTimer? _refreshTimer;

    private bool _visible;

    public SchedulesViewModel()
    {
        Schedules = [];
        Targets = [];
        Days = [];
        Actions = ScheduleText.ActionNames();
        Time = DefaultTime;
        ClashWarning = string.Empty;

        RegisterMessages();
    }

    [ObservableProperty]
    public partial ObservableCollection<ScheduleDisplay> Schedules { get; set; }

    [ObservableProperty]
    public partial List<ScheduleTargetOption> Targets { get; set; }

    [ObservableProperty]
    public partial ScheduleTargetOption? SelectedTarget { get; set; }

    [ObservableProperty]
    public partial List<string> Actions { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RunsSyncJob))]
    [NotifyPropertyChangedFor(nameof(HasNoSyncJobs))]
    public partial int SelectedActionIndex { get; set; }

    public bool RunsSyncJob => SelectedAction == ScheduleAction.RunSyncJob;

    public bool HasNoSyncJobs => RunsSyncJob && _syncJobTargets.Count == 0;

    private ScheduleAction SelectedAction => ScheduleText.ActionAt(SelectedActionIndex);

    [ObservableProperty]
    public partial TimeSpan? Time { get; set; }

    [ObservableProperty]
    public partial ObservableCollection<ScheduleDayOption> Days { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditing))]
    [NotifyPropertyChangedFor(nameof(EditorTitle))]
    public partial ScheduleDisplay? Editing { get; set; }

    public bool IsEditing => Editing is not null;

    public string EditorTitle => Editing is null
        ? AppResources.NewSchedule
        : AppResources.EditSchedule;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasClash))]
    public partial string ClashWarning { get; set; }

    public bool HasClash => ClashWarning.Length != 0;

    [RelayCommand]
    private async Task LoadAsync()
    {
        if (IsBusy)
        {
            return;
        }

        try
        {
            IsBusy = true;

            int selectedAction = SelectedActionIndex;
            Actions = ScheduleText.ActionNames();
            SelectedActionIndex = selectedAction;

            Result<List<DriveGroup>> groups = await Task.Run(() => ScopedHandler.HandleAsync((GetDriveGroups h) => h.Handle()));
            if (groups.IsFailure)
            {
                await DisplayErrorAsync(groups.Error);
                return;
            }

            _groupNames = groups.Value.ToDictionary(group => group.Id, group => group.Name);
            _groupMembers = groups.Value.ToDictionary(
                group => group.Id,
                group => (IReadOnlyCollection<Guid>)group.DriveIds.ToArray());

            Result<List<SyncJob>> syncJobs = await Task.Run(() => ScopedHandler.HandleAsync((GetSyncJobs h) => h.Handle()));
            if (syncJobs.IsFailure)
            {
                await DisplayErrorAsync(syncJobs.Error);
                return;
            }

            _syncJobNames = syncJobs.Value.ToDictionary(job => job.Id, job => job.Name);

            _driveTargets =
            [
                new ScheduleTargetOption(null, AppResources.ScheduleEveryDrive),
                .. groups.Value.Select(group => new ScheduleTargetOption(group.Id, group.Name)),
            ];

            _syncJobTargets = [.. syncJobs.Value.Select(job => new ScheduleTargetOption(null, job.Name, job.Id))];

            ShowTargetsFor(SelectedAction, null);

            await ReloadSchedulesAsync();

            StartNewSchedule();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void StartNewSchedule()
    {
        Editing = null;

        SelectedActionIndex = 0;
        ShowTargetsFor(ScheduleAction.Connect, null);
        Time = DefaultTime;

        SetDays(ScheduleDays.Weekdays);
    }

    [RelayCommand]
    private void Edit(ScheduleDisplay? schedule)
    {
        if (schedule is null)
        {
            return;
        }

        Editing = schedule;

        SelectedActionIndex = ScheduleText.IndexOf(schedule.Action);
        ShowTargetsFor(schedule.Action, schedule);
        Time = schedule.TimeOfDay.ToTimeSpan();

        SetDays(schedule.Days);
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (IsBusy)
        {
            return;
        }

        ScheduleAction action = SelectedAction;
        Guid? groupId = SelectedTarget?.DriveGroupId;
        Guid? syncJobId = SelectedTarget?.SyncJobId;
        TimeOnly time = TimeOnly.FromTimeSpan(Time ?? DefaultTime);
        ScheduleDays days = SelectedDays();

        try
        {
            IsBusy = true;

            ScheduleDisplay? editing = Editing;

            Result result = editing is null
                ? await Task.Run(() => ScopedHandler.HandleAsync((CreateSchedule h) =>
                    h.Handle(new CreateSchedule.Request(groupId, action, time, days, syncJobId))))
                : await Task.Run(() => ScopedHandler.HandleAsync((UpdateSchedule h) =>
                    h.Handle(new UpdateSchedule.Request(editing.Id, groupId, action, time, days, editing.IsEnabled, syncJobId))));

            if (result.IsFailure)
            {
                await DisplayErrorAsync(result.Error);
                return;
            }

            await ReloadSchedulesAsync();

            StartNewSchedule();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task DeleteAsync(ScheduleDisplay? schedule)
    {
        if (schedule is null || IsBusy)
        {
            return;
        }

        bool confirmed = await Shell.Current.DisplayAlertAsync(
            AppResources.DeleteSchedule,
            string.Format(AppResources.DeleteScheduleConfirm, schedule.Title),
            AppResources.Delete,
            AppResources.Cancel);

        if (!confirmed)
        {
            return;
        }

        try
        {
            IsBusy = true;

            Result result = await Task.Run(() => ScopedHandler.HandleAsync((DeleteSchedule h) =>
                h.Handle(new DeleteSchedule.Request(schedule.Id))));

            if (result.IsFailure)
            {
                await DisplayErrorAsync(result.Error);
                return;
            }

            await ReloadSchedulesAsync();

            if (Editing?.Id == schedule.Id)
            {
                StartNewSchedule();
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task RunNowAsync(ScheduleDisplay? schedule)
    {
        if (schedule is null || schedule.IsRunning)
        {
            return;
        }

        try
        {
            if (schedule.Action == ScheduleAction.Disconnect &&
                !await DisconnectConfirmation.ConfirmAsync(await MountedLettersAsync(schedule)))
            {
                return;
            }

            schedule.IsRunning = true;

            await App.ServiceProvider.GetRequiredService<ScheduleService>().RunNowAsync(schedule.Id);
        }
        catch (Exception ex)
        {
            AppLog.For<SchedulesViewModel>().LogError(ex, "Running a schedule by hand failed.");
        }
        finally
        {
            schedule.IsRunning = false;
        }
    }

    [RelayCommand]
    private static void Close()
    {
        WeakReferenceMessenger.Default.Send(new SchedulesMessage(false));
    }

    partial void OnSelectedActionIndexChanged(int oldValue, int newValue)
    {
        bool wasSyncJob = ScheduleText.ActionAt(oldValue) == ScheduleAction.RunSyncJob;

        if (wasSyncJob != RunsSyncJob)
        {
            ShowTargetsFor(SelectedAction, null);
        }

        UpdateClashWarning();
    }

    partial void OnSelectedTargetChanged(ScheduleTargetOption? value) => UpdateClashWarning();

    partial void OnTimeChanged(TimeSpan? value) => UpdateClashWarning();

    partial void OnEditingChanged(ScheduleDisplay? value) => UpdateClashWarning();

    partial void OnSchedulesChanged(ObservableCollection<ScheduleDisplay> value) => UpdateClashWarning();

    private void UpdateClashWarning()
    {
        if (Editing is { IsEnabled: false } || Schedules is null || Days is null)
        {
            ClashWarning = string.Empty;
            return;
        }

        IReadOnlyList<Schedule> clashes = ScheduleClashes.Find(
            Schedules.Select(display => display.Schedule),
            Editing?.Id,
            SelectedTarget?.DriveGroupId,
            SelectedAction,
            TimeOnly.FromTimeSpan(Time ?? DefaultTime),
            SelectedDays(),
            _groupMembers);

        if (clashes.Count == 0)
        {
            ClashWarning = string.Empty;
            return;
        }

        HashSet<Guid> ids = [.. clashes.Select(schedule => schedule.Id)];

        string titles = string.Join(", ", Schedules
            .Where(display => ids.Contains(display.Id))
            .Select(display => display.Title));

        ClashWarning = string.Format(AppResources.ScheduleClash, titles);
    }

    private async Task<IReadOnlyCollection<string>> MountedLettersAsync(ScheduleDisplay schedule)
    {
        Result<List<Drive>> drives = await Task.Run(() => ScopedHandler.HandleAsync((GetDrives h) => h.Handle()));
        if (drives.IsFailure)
        {
            return [];
        }

        HashSet<Guid>? members = schedule.DriveGroupId is Guid groupId
            ? [.. _groupMembers.GetValueOrDefault(groupId) ?? []]
            : null;

        INasConnector nasConnector = App.ServiceProvider.GetRequiredService<INasConnector>();

        return await Task.Run<IReadOnlyCollection<string>>(() => drives.Value
            .Where(drive => (members is null || members.Contains(drive.Id)) && nasConnector.IsMountedFrom(drive))
            .Select(drive => drive.Letter)
            .ToList());
    }

    private void StartRefreshing()
    {
        if (_refreshTimer is not null || Microsoft.Maui.Controls.Application.Current?.Dispatcher is not IDispatcher dispatcher)
        {
            return;
        }

        _refreshTimer = dispatcher.CreateTimer();
        _refreshTimer.Interval = RefreshInterval;
        _refreshTimer.IsRepeating = true;
        _refreshTimer.Tick += (_, _) => RefreshNextRuns();
        _refreshTimer.Start();
    }

    private void StopRefreshing()
    {
        _refreshTimer?.Stop();
        _refreshTimer = null;
    }

    private void RefreshNextRuns()
    {
        DateTime utcNow = App.ServiceProvider.GetRequiredService<IDateTimeProvider>().UtcNow;
        TimeZoneInfo zone = App.ServiceProvider.GetRequiredService<ILocalTimeZone>().Current;

        foreach (ScheduleDisplay schedule in Schedules)
        {
            schedule.Refresh(utcNow, zone);
        }
    }

    private async Task ToggleEnabledAsync(ScheduleDisplay schedule)
    {
        bool wanted = schedule.IsEnabled;

        var request = new UpdateSchedule.Request(
            schedule.Id,
            schedule.DriveGroupId,
            schedule.Action,
            schedule.TimeOfDay,
            schedule.Days,
            wanted,
            schedule.SyncJobId);

        Result result = await Task.Run(() => ScopedHandler.HandleAsync((UpdateSchedule h) => h.Handle(request)));
        if (result.IsFailure)
        {
            schedule.SetEnabledQuietly(!wanted);

            await DisplayErrorAsync(result.Error);

            return;
        }

        schedule.Schedule.Update(
            schedule.DriveGroupId,
            schedule.Action,
            schedule.TimeOfDay,
            schedule.Days,
            wanted,
            schedule.SyncJobId);

        UpdateClashWarning();
    }

    private async Task ReloadSchedulesAsync()
    {
        Result<List<Schedule>> result = await Task.Run(() => ScopedHandler.HandleAsync((GetSchedules h) => h.Handle()));
        if (result.IsFailure)
        {
            await DisplayErrorAsync(result.Error);
            return;
        }

        DateTime utcNow = App.ServiceProvider.GetRequiredService<IDateTimeProvider>().UtcNow;
        TimeZoneInfo zone = App.ServiceProvider.GetRequiredService<ILocalTimeZone>().Current;

        Schedules = [.. result.Value.Select(schedule => new ScheduleDisplay(
            schedule,
            TargetName(schedule),
            utcNow,
            zone,
            ToggleEnabledAsync))];

        if (Editing is ScheduleDisplay editing &&
            Schedules.FirstOrDefault(display => display.Id == editing.Id) is ScheduleDisplay reloaded)
        {
            Editing = reloaded;
        }
    }

    private string? TargetName(Schedule schedule) => schedule switch
    {
        { SyncJobId: Guid jobId } => _syncJobNames.GetValueOrDefault(jobId),
        { DriveGroupId: Guid groupId } => _groupNames.GetValueOrDefault(groupId),
        _ => null,
    };

    private void ShowTargetsFor(ScheduleAction action, ScheduleDisplay? schedule)
    {
        List<ScheduleTargetOption> targets = action == ScheduleAction.RunSyncJob ? _syncJobTargets : _driveTargets;

        if (!ReferenceEquals(Targets, targets))
        {
            Targets = targets;
        }

        SelectedTarget = schedule is null
            ? targets.FirstOrDefault()
            : targets.FirstOrDefault(target =>
                target.DriveGroupId == schedule.DriveGroupId && target.SyncJobId == schedule.SyncJobId)
              ?? targets.FirstOrDefault();

        OnPropertyChanged(nameof(HasNoSyncJobs));
    }

    private void SetDays(ScheduleDays days)
    {
        Days = [.. ScheduleText.WeekInCultureOrder().Select(day => new ScheduleDayOption(day, days.Includes(day)))];

        foreach (ScheduleDayOption option in Days)
        {
            option.PropertyChanged += (_, _) => UpdateClashWarning();
        }

        UpdateClashWarning();
    }

    private ScheduleDays SelectedDays() => Days
        .Where(day => day.IsSelected)
        .Aggregate(ScheduleDays.None, (days, day) => days | day.Day.ToScheduleDay());

    private void RegisterMessages()
    {
        WeakReferenceMessenger.Default.Register<SchedulesMessage>(this, (r, m) =>
        {
            _visible = m.Show;

            if (m.Show)
            {
                StartRefreshing();

                _ = LoadAsync();
            }
            else
            {
                StopRefreshing();
            }
        });

        WeakReferenceMessenger.Default.Register<SchedulesHiddenMessage>(this, (r, m) =>
        {
            _visible = false;

            StopRefreshing();
        });

        WeakReferenceMessenger.Default.Register<SchedulesRanMessage>(this, (r, m) =>
        {
            if (_visible && !IsBusy)
            {
                _ = ReloadSchedulesAsync();
            }
        });
    }
}
