using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Helix.App.Models;
using Helix.App.Resources.Languages;
using Helix.Application.Features.Files.Commands;
using Helix.Application.Features.Files.Contracts;
using Helix.Application.Features.Files.Queries;
using Microsoft.Extensions.Logging;
using System.Collections.ObjectModel;
using System.Globalization;

namespace Helix.App.ViewModels.Files;

public sealed partial class DuplicatesViewModel : FileToolViewModel
{
    public const int SetLimit = 200;

    private string _scannedRoot = string.Empty;

    public DuplicatesViewModel()
    {
        Path = string.Empty;
        Sets = [];
        Summary = string.Empty;
        Warning = string.Empty;
    }

    [ObservableProperty]
    public partial string Path { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSets))]
    public partial ObservableCollection<DuplicateSetDisplay> Sets { get; set; }

    public bool HasSets => Sets.Count > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResult))]
    public partial string Summary { get; set; }

    public bool HasResult => Summary.Length > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasWarning))]
    public partial string Warning { get; set; }

    public bool HasWarning => Warning.Length > 0;

    [RelayCommand]
    private async Task BrowseAsync()
    {
        if (await ChooseFolderAsync() is string path)
        {
            Path = path;
        }
    }

    [RelayCommand]
    private async Task PickDriveAsync()
    {
        if (await ChooseDriveAsync() is string path)
        {
            Path = path;
        }
    }

    [RelayCommand]
    private async Task FindAsync()
    {
        string path = Path;
        var request = new FindDuplicates.Request(path);

        try
        {
            Result<DuplicateReport>? result = await RunToolAsync((progress, token) =>
                ScopedHandler.HandleAsync((FindDuplicates h) => h.Handle(request, progress, token)));

            if (result is null)
            {
                return;
            }

            if (result.IsFailure)
            {
                await DisplayErrorAsync(result.Error);
                return;
            }

            _scannedRoot = path;

            DuplicateReport report = result.Value;

            Sets = [.. report.Sets.Take(SetLimit).Select(set => new DuplicateSetDisplay(set))];

            Summary = report.Sets.Count == 0
                ? string.Format(CultureInfo.CurrentCulture, AppResources.DuplicatesNone, report.Scanned)
                : string.Format(
                    CultureInfo.CurrentCulture,
                    AppResources.DuplicatesSummary,
                    report.Sets.Count,
                    ByteText.Format(report.WastedBytes),
                    report.Scanned);

            if (report.Sets.Count > SetLimit)
            {
                Summary += Environment.NewLine + string.Format(
                    CultureInfo.CurrentCulture,
                    AppResources.FilesMoreNotShown,
                    report.Sets.Count - SetLimit);
            }

            Warning = report.Unreadable > 0
                ? string.Format(CultureInfo.CurrentCulture, AppResources.FilesUnreadable, report.Unreadable)
                : string.Empty;
        }
        catch (Exception ex)
        {
            AppLog.For<DuplicatesViewModel>().LogError(ex, "Finding duplicates failed.");

            Services.Notifier.Error(AppResources.UnexpectedError);
        }
    }

    [RelayCommand]
    private void Keep(DuplicateCopyDisplay? copy)
    {
        if (copy is null)
        {
            return;
        }

        Sets.FirstOrDefault(set => set.Copies.Contains(copy))?.Keep(copy);
    }

    [RelayCommand]
    private Task RemoveSetAsync(DuplicateSetDisplay? set) =>
        set is null ? Task.CompletedTask : RemoveAsync([set]);

    [RelayCommand]
    private Task RemoveAllAsync() => RemoveAsync([.. Sets]);

    private async Task RemoveAsync(IReadOnlyList<DuplicateSetDisplay> sets)
    {
        if (sets.Count == 0 || IsRunning || IsBusy)
        {
            return;
        }

        int files = sets.Sum(set => set.RemovedPaths.Count);

        bool confirmed = await Confirmation.AskAsync(
            AppResources.DuplicatesRemoveTitle,
            string.Format(CultureInfo.CurrentCulture, AppResources.DuplicatesRemoveConfirm, files),
            AppResources.Delete,
            AppResources.Cancel);

        if (!confirmed)
        {
            return;
        }

        List<DuplicateRemoval> removals = [.. sets.Select(set => new DuplicateRemoval(set.KeptPath, set.RemovedPaths))];
        var request = new RemoveDuplicates.Request(_scannedRoot, removals);

        try
        {
            IsBusy = true;

            foreach (DuplicateSetDisplay set in sets)
            {
                set.IsRemoving = true;
            }

            Result<DuplicateRemovalResult> result = await Task.Run(() =>
                ScopedHandler.HandleAsync((RemoveDuplicates h) => h.Handle(request)));

            if (result.IsFailure)
            {
                await DisplayErrorAsync(result.Error);
                return;
            }

            DuplicateRemovalResult outcome = result.Value;

            string message = string.Format(
                CultureInfo.CurrentCulture,
                AppResources.DuplicatesRemoved,
                outcome.Deleted,
                ByteText.Format(outcome.FreedBytes));

            if (outcome.Changed + outcome.Failed > 0)
            {
                Services.Notifier.Warning(string.Format(
                    CultureInfo.CurrentCulture,
                    AppResources.DuplicatesRemovedPartly,
                    message,
                    outcome.Changed + outcome.Failed));
            }
            else
            {
                Services.Notifier.Success(message);
            }

            HashSet<DuplicateSetDisplay> done = [.. sets];
            Sets = [.. Sets.Where(set => !done.Contains(set))];
        }
        catch (Exception ex)
        {
            AppLog.For<DuplicatesViewModel>().LogError(ex, "Removing duplicates failed.");

            Services.Notifier.Error(AppResources.UnexpectedError);
        }
        finally
        {
            foreach (DuplicateSetDisplay set in sets)
            {
                set.IsRemoving = false;
            }

            IsBusy = false;
        }
    }
}
