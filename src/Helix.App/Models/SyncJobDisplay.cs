using CommunityToolkit.Mvvm.ComponentModel;
using Helix.App.Resources.Languages;
using Helix.Domain.SyncJobs;
using System.Globalization;

namespace Helix.App.Models;

public sealed partial class SyncJobDisplay : ObservableObject
{
    public SyncJobDisplay(SyncJob job, TimeZoneInfo zone)
    {
        Job = job;
        Id = job.Id;
        Name = job.Name;
        Route = $"{job.SourcePath}  →  {job.DestinationPath}";
        Mode = job.Mirrors ? AppResources.SyncModeMirror : AppResources.SyncModeCopy;

        LastRun = job.LastRunOnUtc is DateTime lastRun
            ? string.Format(
                CultureInfo.CurrentCulture,
                job.LastRunFailed > 0 ? AppResources.SyncLastRunFailed : AppResources.SyncLastRun,
                ScheduleText.LastRan(lastRun, zone),
                job.LastRunCopied,
                job.LastRunDeleted,
                job.LastRunFailed)
            : AppResources.SyncNeverRun;

        HasFailures = job.LastRunFailed > 0;
    }

    public SyncJob Job { get; }

    public Guid Id { get; }

    public string Name { get; }

    public string Route { get; }

    public string Mode { get; }

    public string LastRun { get; }

    public bool HasFailures { get; }

    [ObservableProperty]
    public partial bool IsRunning { get; set; }
}
