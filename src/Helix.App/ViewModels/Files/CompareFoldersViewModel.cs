using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Helix.App.Icons;
using Helix.App.Models;
using Helix.App.Resources.Languages;
using Helix.Application.Features.Files.Contracts;
using Helix.Application.Features.Files.Queries;
using Helix.Domain.SyncJobs;
using Microsoft.Extensions.Logging;
using System.Collections.ObjectModel;
using System.Globalization;

namespace Helix.App.ViewModels.Files;

public sealed partial class CompareFoldersViewModel : FileToolViewModel
{
    public const int LineLimit = 300;

    public CompareFoldersViewModel()
    {
        SourcePath = string.Empty;
        DestinationPath = string.Empty;
        Comparisons = [AppResources.CompareBySizeAndTime, AppResources.CompareByChecksum];
        Lines = [];
        Summary = string.Empty;
        Warning = string.Empty;
    }

    [ObservableProperty]
    public partial string SourcePath { get; set; }

    [ObservableProperty]
    public partial string DestinationPath { get; set; }

    [ObservableProperty]
    public partial List<string> Comparisons { get; set; }

    [ObservableProperty]
    public partial int SelectedComparisonIndex { get; set; }

    [ObservableProperty]
    public partial ObservableCollection<FileLineDisplay> Lines { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResult))]
    public partial string Summary { get; set; }

    public bool HasResult => Summary.Length > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasWarning))]
    public partial string Warning { get; set; }

    public bool HasWarning => Warning.Length > 0;

    [RelayCommand]
    private void Load()
    {
        int selected = SelectedComparisonIndex;
        Comparisons = [AppResources.CompareBySizeAndTime, AppResources.CompareByChecksum];
        SelectedComparisonIndex = selected;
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
    private void Swap()
    {
        (SourcePath, DestinationPath) = (DestinationPath, SourcePath);
    }

    [RelayCommand]
    private async Task CompareAsync()
    {
        FileComparison comparison = SelectedComparisonIndex == 1 ? FileComparison.Checksum : FileComparison.SizeAndTime;
        var request = new CompareFolders.Request(SourcePath, DestinationPath, comparison);

        try
        {
            Result<FolderComparison>? result = await RunToolAsync((progress, token) =>
                ScopedHandler.HandleAsync((CompareFolders h) => h.Handle(request, progress, token)));

            if (result is null)
            {
                return;
            }

            if (result.IsFailure)
            {
                await DisplayErrorAsync(result.Error);
                return;
            }

            Show(result.Value);
        }
        catch (Exception ex)
        {
            AppLog.For<CompareFoldersViewModel>().LogError(ex, "Comparing folders failed.");

            Services.Notifier.Error(AppResources.UnexpectedError);
        }
    }

    private void Show(FolderComparison result)
    {
        Summary = result.IsInSync
            ? string.Format(CultureInfo.CurrentCulture, AppResources.CompareInSync, result.Identical)
            : string.Format(
                CultureInfo.CurrentCulture,
                AppResources.CompareSummary,
                result.OnlyInSource.Count,
                result.OnlyInDestination.Count,
                result.Different.Count,
                result.Identical);

        int unreadable = result.SourceUnreadable + result.DestinationUnreadable;
        Warning = unreadable > 0
            ? string.Format(CultureInfo.CurrentCulture, AppResources.FilesUnreadable, unreadable)
            : string.Empty;

        IEnumerable<FileLineDisplay> lines = result.OnlyInSource
            .Select(file => new FileLineDisplay(IconFont.ArrowRight, file.RelativePath, Detail(AppResources.CompareOnlyInSource, file.SourceLength), false))
            .Concat(result.OnlyInDestination
                .Select(file => new FileLineDisplay(IconFont.ArrowLeft, file.RelativePath, Detail(AppResources.CompareOnlyInDestination, file.DestinationLength), true)))
            .Concat(result.Different
                .Select(file => new FileLineDisplay(IconFont.ExchangeAlt, file.RelativePath, Different(file), false)));

        Lines = [.. lines.Take(LineLimit)];

        int hidden = result.OnlyInSource.Count + result.OnlyInDestination.Count + result.Different.Count - LineLimit;
        if (hidden > 0)
        {
            Summary += Environment.NewLine + string.Format(CultureInfo.CurrentCulture, AppResources.FilesMoreNotShown, hidden);
        }
    }

    private static string Detail(string where, long? length) =>
        length is long bytes ? $"{where} · {ByteText.Format(bytes)}" : where;

    private static string Different(FileDifference file)
    {
        string source = file.SourceLength is long sourceBytes ? ByteText.Format(sourceBytes) : "?";
        string destination = file.DestinationLength is long destinationBytes ? ByteText.Format(destinationBytes) : "?";
        string newer = file.SourceLastWriteUtc > file.DestinationLastWriteUtc
            ? AppResources.CompareSourceNewer
            : file.SourceLastWriteUtc < file.DestinationLastWriteUtc
                ? AppResources.CompareDestinationNewer
                : AppResources.CompareContentDiffers;

        return $"{newer} · {source} / {destination}";
    }
}
