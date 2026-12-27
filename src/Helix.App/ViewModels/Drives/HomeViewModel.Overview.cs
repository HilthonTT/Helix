using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Helix.App.Controls;
using Helix.App.Messaging.NasSystems;
using Helix.App.Messaging.Navigation;
using Helix.App.Models;
using Helix.App.Resources.Languages;
using Helix.App.Services;
using Helix.Application.Abstractions.Storage;
using Helix.Application.Core.NasSystems;
using Helix.Application.Features.Auditlogs.Contracts;
using Helix.Application.Features.Auditlogs.Queries;
using Helix.Application.Features.Drives.Contracts;
using Helix.Application.Features.Drives.Queries;
using Helix.Application.Features.NasSystems.Contracts;
using Helix.Domain.Auditlogs;
using Microsoft.Extensions.Logging;
using System.Globalization;

namespace Helix.App.ViewModels.Drives;

internal sealed partial class HomeViewModel
{
    private const string TabPreferenceKey = "Dashboard.Tab";
    private const string OverviewTab = "overview";
    private const string DrivesTab = "drives";
    private const int RecentEventCount = 6;
    private const int LegendSlots = 4;
    private static readonly TimeSpan OverviewThrottle = TimeSpan.FromSeconds(15);

    private static readonly AuditAction[] ChangeActions =
        [AuditAction.DriveCreated, AuditAction.DriveUpdated, AuditAction.DriveDeleted];

    private readonly SemaphoreSlim _overviewGate = new(1, 1);
    private DateTime _overviewFetchedOnUtc = DateTime.MinValue;
    private int _overviewPending;

    public static IReadOnlyList<string> ActivitySeriesKeys { get; } = ["Warning", "Success", "Danger", "Series1"];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowDrivesTab))]
    public partial bool ShowOverview { get; set; }

    public bool ShowDrivesTab => !ShowOverview;

    [ObservableProperty]
    public partial IReadOnlyList<ChartSegment> ConnectivitySegments { get; set; }

    [ObservableProperty]
    public partial int AttentionCount { get; set; }

    [ObservableProperty]
    public partial int IdleCount { get; set; }

    [ObservableProperty]
    public partial string ConnectedShare { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<ChartSegment> StorageSegments { get; set; }

    [ObservableProperty]
    public partial double StorageTotalBytes { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<LegendRowDisplay> StorageLegend { get; set; }

    [ObservableProperty]
    public partial string StorageUsedShare { get; set; }

    [ObservableProperty]
    public partial string StorageUsedText { get; set; }

    [ObservableProperty]
    public partial string StorageFreeText { get; set; }

    [ObservableProperty]
    public partial string StorageCapacityText { get; set; }

    [ObservableProperty]
    public partial bool HasVolumes { get; set; }

    [ObservableProperty]
    public partial int DropCount { get; set; }

    [ObservableProperty]
    public partial int RecoveryCount { get; set; }

    [ObservableProperty]
    public partial int FailedReconnectCount { get; set; }

    [ObservableProperty]
    public partial int DropsLastWeek { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<LegendRowDisplay> DropLegend { get; set; }

    [ObservableProperty]
    public partial bool HasDrops { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<ChartColumn> ActivityColumns { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<LegendRowDisplay> ActivityLegend { get; set; }

    [ObservableProperty]
    public partial string ActivitySummary { get; set; }

    [ObservableProperty]
    public partial int ActivityTotal { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<RecentEventDisplay> RecentEvents { get; set; }

    [ObservableProperty]
    public partial bool HasRecentEvents { get; set; }

    [ObservableProperty]
    public partial int NasCriticalCount { get; set; }

    [ObservableProperty]
    public partial int NasWarningCount { get; set; }

    [ObservableProperty]
    public partial int NasHealthyCount { get; set; }

    [ObservableProperty]
    public partial int NasOfflineCount { get; set; }

    [ObservableProperty]
    public partial int NasCount { get; set; }

    [ObservableProperty]
    public partial bool HasNoNas { get; set; }

    public string ReliabilityWindow => string.Format(
        CultureInfo.CurrentCulture,
        AppResources.PastDays,
        GetEstateReliability.WindowDays);

    public string ActivityWindow => string.Format(
        CultureInfo.CurrentCulture,
        AppResources.PastDays,
        GetActivityTrend.DefaultDays);

    private void OnOverviewCultureChanged()
    {
        OnPropertyChanged(nameof(ReliabilityWindow));
        OnPropertyChanged(nameof(ActivityWindow));
    }

    partial void OnShowOverviewChanged(bool value) =>
        WeakReferenceMessenger.Default.Send(new HomeSectionChangedMessage(value));

    private void InitializeOverview()
    {
        ShowOverview = ReadTabPreference();

        WeakReferenceMessenger.Default.Send(new HomeSectionChangedMessage(ShowOverview));

        WeakReferenceMessenger.Default.Register<ShowHomeSectionMessage>(this, (r, m) =>
            ((HomeViewModel)r).ShowTab(m.ShowOverview ? OverviewTab : DrivesTab));

        ConnectivitySegments = [];
        ConnectedShare = "–";
        StorageSegments = [];
        StorageLegend = [];
        StorageUsedShare = "–";
        StorageUsedText = "–";
        StorageFreeText = "–";
        StorageCapacityText = "–";
        DropLegend = [];
        ActivityColumns = [];
        ActivityLegend = [];
        ActivitySummary = string.Empty;
        RecentEvents = [];

        WeakReferenceMessenger.Default.Register<NasHealthChangedMessage>(this, (r, m) =>
            ((HomeViewModel)r).ShowNasSummary(m.Systems));

        if (App.ServiceProvider.GetRequiredService<NasHealthService>().Latest is { } latest)
        {
            ShowNasSummary(latest);
        }
    }

    [RelayCommand]
    private void ShowTab(string tab)
    {
        ShowOverview = tab != DrivesTab;

        try
        {
            Preferences.Default.Set(TabPreferenceKey, ShowOverview ? OverviewTab : DrivesTab);
        }
        catch (Exception ex)
        {
            AppLog.For<HomeViewModel>().LogWarning(ex, "The dashboard tab could not be remembered.");
        }

        if (ShowOverview)
        {
            _ = FetchOverviewAsync(force: false);
        }
    }

    [RelayCommand]
    private static async Task OpenAuditlogsAsync()
    {
        try
        {
            await Shell.Current.GoToAsync($"//{PageNames.AuditlogsPage}");

            WeakReferenceMessenger.Default.Send(new PageChangedMessage(PageNames.AuditlogsPage));
        }
        catch (Exception ex)
        {
            AppLog.For<HomeViewModel>().LogError(ex, "The audit log could not be opened from the dashboard.");
        }
    }

    private static bool ReadTabPreference()
    {
        try
        {
            return Preferences.Default.Get(TabPreferenceKey, OverviewTab) != DrivesTab;
        }
        catch (Exception)
        {
            return true;
        }
    }

    public async Task FetchOverviewAsync(bool force)
    {
        if (!force && DateTime.UtcNow - _overviewFetchedOnUtc < OverviewThrottle)
        {
            return;
        }

        if (!await _overviewGate.WaitAsync(0))
        {
            if (force)
            {
                Interlocked.Exchange(ref _overviewPending, 1);
            }

            return;
        }

        try
        {
            do
            {
                Interlocked.Exchange(ref _overviewPending, 0);

                _overviewFetchedOnUtc = DateTime.UtcNow;

                (Result<List<DriveReliabilityEntry>> reliability,
                 Result<ActivityTrend> trend,
                 Result<AuditlogPage> recent) = await Task.Run(async () => (
                    await ScopedHandler.HandleAsync((GetEstateReliability h) => h.Handle()),
                    await ScopedHandler.HandleAsync((GetActivityTrend h) => h.Handle(new GetActivityTrend.Request())),
                    await ScopedHandler.HandleAsync((GetAuditlogs h) => h.Handle(new GetAuditlogs.Request(0, RecentEventCount)))));

                if (reliability.IsSuccess)
                {
                    ShowReliability(reliability.Value);
                }

                if (trend.IsSuccess)
                {
                    ShowActivity(trend.Value);
                }

                if (recent.IsSuccess)
                {
                    DateTime utcNow = DateTime.UtcNow;

                    RecentEvents = SameList.Keep(
                        RecentEvents,
                        [.. recent.Value.Items.Select(row => new RecentEventDisplay(row, utcNow))]);
                    HasRecentEvents = RecentEvents.Count > 0;
                }
            }
            while (Interlocked.Exchange(ref _overviewPending, 0) == 1);
        }
        catch (Exception ex)
        {
            AppLog.For<HomeViewModel>().LogError(ex, "Failed to load the dashboard overview.");
        }
        finally
        {
            _overviewGate.Release();
        }
    }

    private void ShowConnectivity()
    {
        int total = _allDrives.Count;
        int connected = _allDrives.Count(drive => drive.Connected);

        AttentionCount = _allDrives.Count(drive => drive.NeedsAttention);
        IdleCount = total - connected - AttentionCount;

        ConnectivitySegments = SameList.Keep(ConnectivitySegments,
        [
            new ChartSegment(connected, "Success", AppResources.Connected),
            new ChartSegment(AttentionCount, "Danger", AppResources.NeedsAttention),
            new ChartSegment(IdleCount, "BorderStrong", AppResources.Disconnected),
        ]);

        ConnectedShare = total == 0 ? "–" : Share(connected, total);
    }

    private void ShowVolumes(IReadOnlyList<VolumeUsage> volumes, IReadOnlyList<DriveDisplay> rows)
    {
        long used = volumes.Sum(volume => volume.UsedBytes);
        long total = volumes.Sum(volume => volume.TotalBytes);

        HasVolumes = volumes.Count > 0 && total > 0;
        StorageTotalBytes = total;
        StorageUsedShare = total <= 0 ? "–" : Share(used, total);
        StorageUsedText = total <= 0 ? "–" : ByteText.Format(used);
        StorageFreeText = total <= 0 ? "–" : ByteText.Format(Math.Max(0, total - used));
        StorageCapacityText = total <= 0 ? "–" : ByteText.Format(total);

        VolumeUsage[] ordered = [.. volumes.OrderByDescending(volume => volume.UsedBytes)];

        List<ChartSegment> segments = [];
        List<LegendRowDisplay> legend = [];

        for (int i = 0; i < ordered.Length && i < LegendSlots; i++)
        {
            VolumeUsage volume = ordered[i];
            string key = $"Series{i + 1}";
            string label = VolumeLabel(volume, rows);

            segments.Add(new ChartSegment(volume.UsedBytes, key, label));
            legend.Add(new LegendRowDisplay(
                key,
                label,
                volume.TotalBytes <= 0 ? "–" : Share(volume.UsedBytes, volume.TotalBytes),
                StorageUsageHelper.FormatCombined(volume.UsedBytes, volume.TotalBytes),
                StorageUsageHelper.Fraction(volume.UsedBytes, volume.TotalBytes)));
        }

        if (ordered.Length > LegendSlots)
        {
            VolumeUsage[] rest = ordered[LegendSlots..];
            long restUsed = rest.Sum(volume => volume.UsedBytes);
            long restTotal = rest.Sum(volume => volume.TotalBytes);

            segments.Add(new ChartSegment(restUsed, "TextFaint", AppResources.Others));
            legend.Add(new LegendRowDisplay(
                "TextFaint",
                AppResources.Others,
                restTotal <= 0 ? "–" : Share(restUsed, restTotal),
                StorageUsageHelper.FormatCombined(restUsed, restTotal),
                StorageUsageHelper.Fraction(restUsed, restTotal)));
        }

        StorageSegments = SameList.Keep(StorageSegments, segments);
        StorageLegend = SameList.Keep(StorageLegend, legend);
    }

    private static string VolumeLabel(VolumeUsage volume, IReadOnlyList<DriveDisplay> rows)
    {
        string[] names = [.. volume.Letters
            .Select(letter => rows.FirstOrDefault(row => string.Equals(row.Letter, letter, StringComparison.OrdinalIgnoreCase)))
            .Where(row => row is not null)
            .Select(row => $"{row!.Letter}: {row.Name}")];

        return names.Length switch
        {
            0 => string.Join(", ", volume.Letters.Select(letter => $"{letter}:")),
            1 => names[0],
            _ => $"{names[0]} +{names.Length - 1}",
        };
    }

    private void ShowReliability(List<DriveReliabilityEntry> entries)
    {
        DropCount = entries.Sum(entry => entry.Reliability.Drops);
        DropsLastWeek = entries.Sum(entry => entry.Reliability.DropsLastWeek);
        RecoveryCount = entries.Sum(entry => entry.Reliability.Recoveries);
        FailedReconnectCount = entries.Sum(entry => entry.Reliability.FailedReconnects);

        DriveReliabilityEntry[] dropped = [.. entries
            .Where(entry => entry.Reliability.Drops > 0)
            .OrderByDescending(entry => entry.Reliability.Drops)];

        int rest = dropped.Skip(LegendSlots).Sum(entry => entry.Reliability.Drops);
        double most = Math.Max(rest, dropped.Length == 0 ? 0 : dropped[0].Reliability.Drops);

        List<LegendRowDisplay> legend = [];

        for (int i = 0; i < dropped.Length && i < LegendSlots; i++)
        {
            DriveReliabilityEntry entry = dropped[i];
            string key = $"Series{i + 1}";
            string label = $"{entry.Letter}: {entry.Name}";

            legend.Add(new LegendRowDisplay(
                key,
                label,
                Count(entry.Reliability.Drops),
                Fraction: entry.Reliability.Drops / most));
        }

        if (dropped.Length > LegendSlots)
        {
            legend.Add(new LegendRowDisplay("TextFaint", AppResources.Others, Count(rest), Fraction: rest / most));
        }

        DropLegend = SameList.Keep(DropLegend, legend);
        HasDrops = dropped.Length > 0;
    }

    private void ShowActivity(ActivityTrend trend)
    {
        string[] names =
        [
            AppResources.ActivityDisconnected,
            AppResources.ActivityReconnected,
            AppResources.ActivityReconnectFailed,
            AppResources.ActivityChanges,
        ];

        ActivityColumns = SameList.Keep(ActivityColumns, [.. trend.Days.Select(day =>
        {
            double[] values =
            [
                day.Count(AuditAction.DriveDisconnected),
                day.Count(AuditAction.DriveReconnected),
                day.Count(AuditAction.DriveReconnectFailed),
                ChangeActions.Sum(day.Count),
            ];

            string date = day.Date.ToString("D", CultureInfo.CurrentCulture);
            string detail = string.Join(
                Environment.NewLine,
                values.Select((value, i) => $"{names[i]}: {value.ToString(CultureInfo.CurrentCulture)}"));

            return new ChartColumn(
                day.Date.Day.ToString(CultureInfo.CurrentCulture),
                values,
                $"{date}{Environment.NewLine}{detail}");
        })]);

        int[] totals =
        [
            trend.Count(AuditAction.DriveDisconnected),
            trend.Count(AuditAction.DriveReconnected),
            trend.Count(AuditAction.DriveReconnectFailed),
            ChangeActions.Sum(trend.Count),
        ];

        ActivityLegend = SameList.Keep(ActivityLegend, [.. totals.Select((total, i) =>
            new LegendRowDisplay(ActivitySeriesKeys[i], names[i], Count(total)))]);

        ActivityTotal = trend.Total;
        ActivitySummary = string.Format(
            CultureInfo.CurrentCulture,
            AppResources.ActivitySummary,
            trend.Total,
            trend.AveragePerDay.ToString("0.#", CultureInfo.CurrentCulture),
            trend.AffectedDrives);
    }

    private void ShowNasSummary(IReadOnlyList<NasSystemHealth> systems)
    {
        NasCount = systems.Count;
        HasNoNas = systems.Count == 0;
        NasOfflineCount = systems.Count(system => !system.IsReachable);
        NasCriticalCount = systems.Count(system =>
            system.IsReachable && system.Issues.Any(issue => issue.Severity == NasIssueSeverity.Critical));
        NasWarningCount = systems.Count(system =>
            system.IsReachable && system.Issues.Count > 0 && system.Issues.All(issue => issue.Severity != NasIssueSeverity.Critical));
        NasHealthyCount = systems.Count(system => system.IsReachable && system.Issues.Count == 0);
    }

    private static string Count(int value) => value.ToString(CultureInfo.CurrentCulture);

    private static string Share(double part, double whole) =>
        (part / whole).ToString("P0", CultureInfo.CurrentCulture);
}
