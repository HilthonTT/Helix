using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Helix.App.Icons;
using Helix.App.Models;
using Helix.App.Resources.Languages;
using Helix.Application.Abstractions.Time;
using Helix.Application.Features.SyncJobs.Commands;
using Helix.Application.Features.SyncJobs.Contracts;
using Helix.Application.Features.SyncJobs.Queries;
using Helix.Domain.SyncJobs;
using Microsoft.Extensions.Logging;
using System.Collections.ObjectModel;
using System.Globalization;

namespace Helix.App.ViewModels.Files;

public sealed partial class SyncJobsViewModel : FileToolViewModel
{
    public const int PreviewLimit = 200;

    private const int ConfirmLimit = 8;

    public SyncJobsViewModel()
    {
        Jobs = [];
        PreviewLines = [];
        Modes = [AppResources.SyncModeCopy, AppResources.SyncModeMirror];
        Comparisons = [AppResources.CompareBySizeAndTime, AppResources.CompareByChecksum];
        Name = string.Empty;
        SourcePath = string.Empty;
        DestinationPath = string.Empty;
        PreviewSummary = string.Empty;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasJobs))]
    public partial ObservableCollection<SyncJobDisplay> Jobs { get; set; }

    public bool HasJobs => Jobs.Count > 0;

    [ObservableProperty]
    public partial List<string> Modes { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMirror))]
    public partial int SelectedModeIndex { get; set; }

    public bool IsMirror => SelectedModeIndex == 1;

    [ObservableProperty]
    public partial List<string> Comparisons { get; set; }

    [ObservableProperty]
    public partial int SelectedComparisonIndex { get; set; }

    [ObservableProperty]
    public partial string Name { get; set; }

    [ObservableProperty]
    public partial string SourcePath { get; set; }

    [ObservableProperty]
    public partial string DestinationPath { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditing))]
    [NotifyPropertyChangedFor(nameof(EditorTitle))]
    public partial SyncJobDisplay? Editing { get; set; }

    public bool IsEditing => Editing is not null;

    public string EditorTitle => Editing is null ? AppResources.NewSyncJob : AppResources.EditSyncJob;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPreview))]
    public partial ObservableCollection<FileLineDisplay> PreviewLines { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPreview))]
    public partial string PreviewSummary { get; set; }

    public bool HasPreview => PreviewSummary.Length > 0;

    [RelayCommand]
    private async Task LoadAsync()
    {
        int mode = SelectedModeIndex;
        int comparison = SelectedComparisonIndex;

        Modes = [AppResources.SyncModeCopy, AppResources.SyncModeMirror];
        Comparisons = [AppResources.CompareBySizeAndTime, AppResources.CompareByChecksum];

        SelectedModeIndex = mode;
        SelectedComparisonIndex = comparison;

        await ReloadAsync();
    }

    [RelayCommand]
    private void StartNew()
    {
        Editing = null;
        Name = string.Empty;
        SourcePath = string.Empty;
        DestinationPath = string.Empty;
        SelectedModeIndex = 0;
        SelectedComparisonIndex = 0;
    }

    [RelayCommand]
    private void Edit(SyncJobDisplay? job)
    {
        if (job is null)
        {
            return;
        }

        Editing = job;
        Name = job.Job.Name;
        SourcePath = job.Job.SourcePath;
        DestinationPath = job.Job.DestinationPath;
        SelectedModeIndex = job.Job.Mirrors ? 1 : 0;
        SelectedComparisonIndex = job.Job.Comparison == FileComparison.Checksum ? 1 : 0;
    }

    [RelayCommand]
    private async Task BrowseSourceAsync()
    {
        if (await ChooseFolderAsync() is string path)
        {
            SourcePath = path;
        }
    }

    [RelayCommand]
    private async Task BrowseDestinationAsync()
    {
        if (await ChooseFolderAsync() is string path)
        {
            DestinationPath = path;
        }
    }

    [RelayCommand]
    private async Task PickSourceDriveAsync()
    {
        if (await ChooseDriveAsync() is string path)
        {
            SourcePath = path;
        }
    }

    [RelayCommand]
    private async Task PickDestinationDriveAsync()
    {
        if (await ChooseDriveAsync() is string path)
        {
            DestinationPath = path;
        }
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (IsBusy || IsRunning)
        {
            return;
        }

        SyncMode mode = SelectedModeIndex == 1 ? SyncMode.Mirror : SyncMode.Copy;
        FileComparison comparison = SelectedComparisonIndex == 1 ? FileComparison.Checksum : FileComparison.SizeAndTime;

        string name = Name;
        string source = SourcePath;
        string destination = DestinationPath;
        SyncJobDisplay? editing = Editing;

        try
        {
            IsBusy = true;

            Result<SyncJob> result = editing is null
                ? await Task.Run(() => ScopedHandler.HandleAsync((CreateSyncJob h) =>
                    h.Handle(new CreateSyncJob.Request(name, source, destination, mode, comparison))))
                : await Task.Run(() => ScopedHandler.HandleAsync((UpdateSyncJob h) =>
                    h.Handle(new UpdateSyncJob.Request(editing.Id, name, source, destination, mode, comparison))));

            if (result.IsFailure)
            {
                await DisplayErrorAsync(result.Error);
                return;
            }

            await DisplaySuccessAsync(string.Format(CultureInfo.CurrentCulture, AppResources.SyncJobSaved, result.Value.Name));

            await ReloadAsync();

            StartNew();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task DeleteAsync(SyncJobDisplay? job)
    {
        if (job is null || IsBusy || IsRunning)
        {
            return;
        }

        bool confirmed = await Confirmation.AskAsync(
            AppResources.DeleteSyncJob,
            string.Format(CultureInfo.CurrentCulture, AppResources.DeleteSyncJobConfirm, job.Name),
            AppResources.Delete,
            AppResources.Cancel);

        if (!confirmed)
        {
            return;
        }

        try
        {
            IsBusy = true;

            Result result = await Task.Run(() => ScopedHandler.HandleAsync((DeleteSyncJob h) =>
                h.Handle(new DeleteSyncJob.Request(job.Id))));

            if (result.IsFailure)
            {
                await DisplayErrorAsync(result.Error);
                return;
            }

            if (Editing?.Id == job.Id)
            {
                StartNew();
            }

            await ReloadAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private Task PreviewAsync(SyncJobDisplay? job) => ExecuteAsync(job, dryRun: true);

    [RelayCommand]
    private async Task RunAsync(SyncJobDisplay? job)
    {
        if (job is null || IsRunning || IsBusy)
        {
            return;
        }

        if (!job.Job.Mirrors)
        {
            await ExecuteAsync(job, dryRun: false);
            return;
        }

        IReadOnlyList<string>? deletions = await PlanDeletionsAsync(job);
        if (deletions is null)
        {
            return;
        }

        bool confirmed = await Confirmation.AskAsync(
            AppResources.SyncMirrorConfirmTitle,
            MirrorQuestion(job.Name, deletions),
            AppResources.SyncRun,
            AppResources.Cancel);

        if (confirmed)
        {
            await ExecuteAsync(job, dryRun: false, deletions);
        }
    }

    private async Task<IReadOnlyList<string>?> PlanDeletionsAsync(SyncJobDisplay job)
    {
        job.IsRunning = true;

        try
        {
            var request = new RunSyncJob.Request(job.Id, DryRun: true, DeletionsOnly: true);

            Result<SyncJobRun>? plan = await RunToolAsync((progress, token) =>
                ScopedHandler.HandleAsync((RunSyncJob h) => h.Handle(request, progress, token)));

            if (plan is null)
            {
                return null;
            }

            if (plan.IsFailure)
            {
                await DisplayErrorAsync(plan.Error);
                return null;
            }

            return plan.Value.Deletions;
        }
        catch (Exception ex)
        {
            AppLog.For<SyncJobsViewModel>().LogError(ex, "Planning a mirror failed.");

            Services.Notifier.Error(AppResources.UnexpectedError);

            return null;
        }
        finally
        {
            job.IsRunning = false;
        }
    }

    private static string MirrorQuestion(string name, IReadOnlyList<string> deletions)
    {
        if (deletions.Count == 0)
        {
            return string.Format(CultureInfo.CurrentCulture, AppResources.SyncMirrorConfirmNothing, name);
        }

        List<string> lines =
        [
            string.Format(CultureInfo.CurrentCulture, AppResources.SyncMirrorConfirm, name, deletions.Count),
            string.Empty,
            .. deletions.Take(ConfirmLimit),
        ];

        if (deletions.Count > ConfirmLimit)
        {
            lines.Add(string.Format(CultureInfo.CurrentCulture, AppResources.FilesMoreNotShown, deletions.Count - ConfirmLimit));
        }

        return string.Join(Environment.NewLine, lines);
    }

    [RelayCommand]
    private void ClosePreview()
    {
        PreviewLines = [];
        PreviewSummary = string.Empty;
    }

    private async Task ExecuteAsync(SyncJobDisplay? job, bool dryRun, IReadOnlyList<string>? approvedDeletions = null)
    {
        if (job is null || IsRunning || IsBusy)
        {
            return;
        }

        ClosePreview();

        job.IsRunning = true;

        try
        {
            var request = new RunSyncJob.Request(job.Id, dryRun, ApprovedDeletions: approvedDeletions);

            Result<SyncJobRun>? result = await RunToolAsync((progress, token) =>
                ScopedHandler.HandleAsync((RunSyncJob h) => h.Handle(request, progress, token)));

            if (result is null)
            {
                return;
            }

            if (result.IsFailure)
            {
                await DisplayErrorAsync(result.Error);
                return;
            }

            Report(job, result.Value);

            if (!dryRun)
            {
                await ReloadAsync();
            }
        }
        catch (Exception ex)
        {
            AppLog.For<SyncJobsViewModel>().LogError(ex, "Running a sync job failed.");

            Services.Notifier.Error(AppResources.UnexpectedError);
        }
        finally
        {
            job.IsRunning = false;
        }
    }

    private void Report(SyncJobDisplay job, SyncJobRun run)
    {
        if (run.DeletionsHeld)
        {
            Services.Notifier.Warning(AppResources.SyncDeletionsHeld);
        }

        if (run.DeletionsHeldByFailures)
        {
            Services.Notifier.Warning(AppResources.SyncDeletionsHeldByFailures);
        }

        if (run.DeletionsUnconfirmed > 0 && !run.DeletionsHeldByFailures)
        {
            Services.Notifier.Warning(string.Format(
                CultureInfo.CurrentCulture,
                AppResources.SyncDeletionsUnconfirmed,
                run.DeletionsUnconfirmed));
        }

        if (run.DryRun)
        {
            PreviewSummary = run.HasChanges
                ? string.Format(
                    CultureInfo.CurrentCulture,
                    AppResources.SyncPreviewSummary,
                    job.Name,
                    run.Copies.Count,
                    run.Deletions.Count,
                    run.Unchanged)
                : string.Format(CultureInfo.CurrentCulture, AppResources.SyncPreviewNothing, job.Name);

            PreviewLines = [.. run.Copies
                .Select(path => new FileLineDisplay(IconFont.Plus, path, string.Empty, false))
                .Concat(run.Deletions.Select(path => new FileLineDisplay(IconFont.Minus, path, string.Empty, true)))
                .Take(PreviewLimit)];

            int hidden = run.Copies.Count + run.Deletions.Count - PreviewLimit;
            if (hidden > 0)
            {
                PreviewSummary += Environment.NewLine + string.Format(CultureInfo.CurrentCulture, AppResources.FilesMoreNotShown, hidden);
            }

            return;
        }

        string summary = string.Format(
            CultureInfo.CurrentCulture,
            AppResources.SyncRanSummary,
            job.Name,
            run.Copied,
            ByteText.Format(run.CopiedBytes),
            run.Deleted);

        if (run.Cancelled)
        {
            Services.Notifier.Warning(string.Format(CultureInfo.CurrentCulture, AppResources.SyncCancelled, summary));
        }
        else if (run.Failed > 0)
        {
            Services.Notifier.Warning(string.Format(CultureInfo.CurrentCulture, AppResources.SyncRanWithFailures, summary, run.Failed));
        }
        else
        {
            Services.Notifier.Success(summary);
        }
    }

    private async Task ReloadAsync()
    {
        Result<List<SyncJob>> result = await Task.Run(() => ScopedHandler.HandleAsync((GetSyncJobs h) => h.Handle()));
        if (result.IsFailure)
        {
            await DisplayErrorAsync(result.Error);
            return;
        }

        TimeZoneInfo zone = App.ServiceProvider.GetRequiredService<ILocalTimeZone>().Current;

        Jobs = [.. result.Value.Select(job => new SyncJobDisplay(job, zone))];

        if (Editing is SyncJobDisplay editing &&
            Jobs.FirstOrDefault(job => job.Id == editing.Id) is SyncJobDisplay reloaded)
        {
            Editing = reloaded;
        }
    }
}
