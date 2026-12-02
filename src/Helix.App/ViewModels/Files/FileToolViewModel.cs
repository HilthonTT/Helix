using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Helix.App.Resources.Languages;
using Helix.Application.Abstractions.Files;
using System.Globalization;

namespace Helix.App.ViewModels.Files;

public abstract partial class FileToolViewModel : BaseViewModel
{
    private static readonly TimeSpan ProgressInterval = TimeSpan.FromMilliseconds(150);

    private CancellationTokenSource? _cancellation;

    protected FileToolViewModel()
    {
        ProgressText = string.Empty;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsRunning { get; set; }

    public bool IsIdle => !IsRunning;

    [ObservableProperty]
    public partial double ProgressValue { get; set; }

    [ObservableProperty]
    public partial string ProgressText { get; set; }

    [RelayCommand]
    private void Cancel() => _cancellation?.Cancel();

    protected async Task<TResult?> RunToolAsync<TResult>(Func<IProgress<FileProgress>, CancellationToken, Task<TResult>> work)
    {
        if (IsRunning)
        {
            return default;
        }

        using var cancellation = new CancellationTokenSource();
        _cancellation = cancellation;

        IsRunning = true;
        ProgressValue = 0;
        ProgressText = AppResources.FilesScanning;

        var progress = new ThrottledProgress<FileProgress>(Report, ProgressInterval);

        try
        {
            return await Task.Run(() => work(progress, cancellation.Token));
        }
        finally
        {
            _cancellation = null;
            IsRunning = false;
            ProgressText = string.Empty;
        }
    }

    private void Report(FileProgress progress)
    {
        if (!IsRunning)
        {
            return;
        }

        ProgressValue = progress.Fraction;

        string format = progress.Phase switch
        {
            FilePhase.Hashing => AppResources.FilesHashing,
            FilePhase.Copying => AppResources.FilesCopying,
            FilePhase.Deleting => AppResources.FilesDeleting,
            _ => AppResources.FilesScanning,
        };

        ProgressText = progress.Phase == FilePhase.Scanning
            ? format
            : string.Format(CultureInfo.CurrentCulture, format, Math.Min(progress.Done + 1, progress.Total), progress.Total);
    }

    protected static async Task<string?> ChooseFolderAsync() => await FolderChooser.BrowseAsync();

    protected static async Task<string?> ChooseDriveAsync() => await FolderChooser.PickDriveAsync();
}
