using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Helix.App.Models;
using Helix.App.Resources.Languages;
using Helix.Application.Abstractions.Desktop;
using Helix.Application.Features.Files.Contracts;
using Helix.Application.Features.Files.Queries;
using Microsoft.Extensions.Logging;
using System.Collections.ObjectModel;
using System.Globalization;

namespace Helix.App.ViewModels.Files;

public sealed partial class FolderSizesViewModel : FileToolViewModel
{
    public const int RowLimit = 200;

    private readonly Stack<FolderNode> _trail = new();

    public FolderSizesViewModel()
    {
        Path = string.Empty;
        Rows = [];
        Location = string.Empty;
        Summary = string.Empty;
        Warning = string.Empty;
    }

    [ObservableProperty]
    public partial string Path { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResult))]
    [NotifyPropertyChangedFor(nameof(CanGoUp))]
    public partial FolderNode? Current { get; set; }

    public bool HasResult => Current is not null;

    public bool CanGoUp => _trail.Count > 0;

    [ObservableProperty]
    public partial ObservableCollection<FolderSizeRow> Rows { get; set; }

    [ObservableProperty]
    public partial string Location { get; set; }

    [ObservableProperty]
    public partial string Summary { get; set; }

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
    private async Task ScanAsync()
    {
        var request = new MeasureFolder.Request(Path);

        try
        {
            Result<FolderUsage>? result = await RunToolAsync((progress, token) =>
                ScopedHandler.HandleAsync((MeasureFolder h) => h.Handle(request, token)));

            if (result is null)
            {
                return;
            }

            if (result.IsFailure)
            {
                await DisplayErrorAsync(result.Error);
                return;
            }

            _trail.Clear();

            Warning = result.Value.Unreadable > 0
                ? string.Format(CultureInfo.CurrentCulture, AppResources.FilesUnreadable, result.Value.Unreadable)
                : string.Empty;

            Show(result.Value.Root);
        }
        catch (Exception ex)
        {
            AppLog.For<FolderSizesViewModel>().LogError(ex, "Measuring a folder failed.");

            Services.Notifier.Error(AppResources.UnexpectedError);
        }
    }

    [RelayCommand]
    private void Open(FolderSizeRow? row)
    {
        if (row?.Node is not FolderNode node || Current is null || !row.CanOpen)
        {
            return;
        }

        _trail.Push(Current);

        Show(node);
    }

    [RelayCommand]
    private void Up()
    {
        if (_trail.TryPop(out FolderNode? parent))
        {
            Show(parent);
        }
    }

    [RelayCommand]
    private void Reveal(FolderSizeRow? row)
    {
        string? path = row?.Node?.Path ?? Current?.Path;
        if (path is null)
        {
            return;
        }

        Result result = App.ServiceProvider.GetRequiredService<IFileBrowser>().Open(path);
        if (result.IsFailure)
        {
            Services.Notifier.Error(result.Error);
        }
    }

    private void Show(FolderNode node)
    {
        Current = node;
        OnPropertyChanged(nameof(CanGoUp));

        Location = node.Path;
        Summary = string.Format(
            CultureInfo.CurrentCulture,
            AppResources.FolderSizeSummary,
            ByteText.Format(node.Bytes),
            node.Files);

        double total = Math.Max(1, node.Bytes);

        IEnumerable<FolderSizeRow> folders = node.Children
            .Take(RowLimit)
            .Select(child => new FolderSizeRow(
                child.Name,
                ByteText.Format(child.Bytes),
                FilesText(child.Files),
                child.Bytes / total,
                child));

        FolderSizeRow? loose = node.OwnFiles > 0
            ? new FolderSizeRow(
                AppResources.FolderSizeLooseFiles,
                ByteText.Format(node.OwnBytes),
                FilesText(node.OwnFiles),
                node.OwnBytes / total,
                null)
            : null;

        Rows = [.. folders.Append(loose).OfType<FolderSizeRow>().OrderByDescending(row => row.Share)];
    }

    private static string FilesText(int files) =>
        string.Format(CultureInfo.CurrentCulture, files == 1 ? AppResources.FileCountOne : AppResources.FileCountMany, files);
}
