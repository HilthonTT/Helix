using CommunityToolkit.Mvvm.ComponentModel;
using Helix.App.Controls;
using Helix.App.Models;
using Helix.App.Resources.Languages;
using Helix.Application.Features.Auditlogs.Contracts;
using Helix.Application.Features.Auditlogs.Queries;
using Helix.Domain.Auditlogs;
using Microsoft.Extensions.Logging;
using System.Globalization;

namespace Helix.App.ViewModels.Auditlogs;

internal sealed partial class AuditlogsViewModel
{
    public const int AnalyticsDays = 30;

    private static readonly AuditAction[] ChartedActions =
    [
        AuditAction.DriveDisconnected,
        AuditAction.DriveReconnected,
        AuditAction.DriveReconnectFailed,
        AuditAction.DriveCreated,
        AuditAction.DriveUpdated,
        AuditAction.DriveDeleted,
    ];

    public static IReadOnlyList<string> TrendSeriesKeys { get; } = [.. ChartedActions.Select(RecentEventDisplay.ColorFor)];

    public string AnalyticsWindow => string.Format(CultureInfo.CurrentCulture, AppResources.PastDays, AnalyticsDays);

    [ObservableProperty]
    public partial string EventTotalText { get; set; }

    [ObservableProperty]
    public partial string EventAverageText { get; set; }

    [ObservableProperty]
    public partial string DropTotalText { get; set; }

    [ObservableProperty]
    public partial string AffectedDrivesText { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<ChartSegment> TypeSegments { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<LegendRowDisplay> TypeLegend { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<ChartColumn> TrendColumns { get; set; }

    [ObservableProperty]
    public partial bool HasEventsInWindow { get; set; }

    private void InitializeAnalytics()
    {
        EventTotalText = "–";
        EventAverageText = "–";
        DropTotalText = "–";
        AffectedDrivesText = "–";
        TypeSegments = [];
        TypeLegend = [];
        TrendColumns = [];
    }

    public async Task FetchAnalyticsAsync()
    {
        OnPropertyChanged(nameof(AnalyticsWindow));

        try
        {
            Result<ActivityTrend> result = await Task.Run(() => ScopedHandler.HandleAsync(
                (GetActivityTrend h) => h.Handle(new GetActivityTrend.Request(AnalyticsDays))));

            if (result.IsFailure)
            {
                return;
            }

            ShowAnalytics(result.Value);
        }
        catch (Exception ex)
        {
            AppLog.For<AuditlogsViewModel>().LogError(ex, "Failed to load the audit log charts.");
        }
    }

    private void ShowAnalytics(ActivityTrend trend)
    {
        EventTotalText = trend.Total.ToString("N0", CultureInfo.CurrentCulture);
        EventAverageText = trend.AveragePerDay.ToString("0.#", CultureInfo.CurrentCulture);
        DropTotalText = trend.Count(AuditAction.DriveDisconnected).ToString("N0", CultureInfo.CurrentCulture);
        AffectedDrivesText = trend.AffectedDrives.ToString("N0", CultureInfo.CurrentCulture);
        HasEventsInWindow = trend.Total > 0;

        TypeSegments = [.. ChartedActions.Select(action =>
            new ChartSegment(trend.Count(action), RecentEventDisplay.ColorFor(action), ActionName(action)))];

        TypeLegend = [.. ChartedActions.Select(action => new LegendRowDisplay(
            RecentEventDisplay.ColorFor(action),
            ActionName(action),
            trend.Count(action).ToString("N0", CultureInfo.CurrentCulture),
            trend.Total == 0 ? string.Empty : ((double)trend.Count(action) / trend.Total).ToString("P0", CultureInfo.CurrentCulture)))];

        TrendColumns = [.. trend.Days.Select(day => new ChartColumn(
            day.Date.Day.ToString(CultureInfo.CurrentCulture),
            [.. ChartedActions.Select(action => (double)day.Count(action))],
            day.Date.ToString("D", CultureInfo.CurrentCulture) + Environment.NewLine + string.Join(
                Environment.NewLine,
                ChartedActions
                    .Where(action => day.Count(action) > 0)
                    .Select(action => $"{ActionName(action)}: {day.Count(action).ToString(CultureInfo.CurrentCulture)}"))))];
    }

    private static string ActionName(AuditAction action) => action switch
    {
        AuditAction.DriveDisconnected => AppResources.ActivityDisconnected,
        AuditAction.DriveReconnected => AppResources.ActivityReconnected,
        AuditAction.DriveReconnectFailed => AppResources.ActivityReconnectFailed,
        AuditAction.DriveCreated => AppResources.ActivityCreated,
        AuditAction.DriveUpdated => AppResources.ActivityUpdated,
        AuditAction.DriveDeleted => AppResources.ActivityDeleted,
        _ => action.ToString(),
    };
}
