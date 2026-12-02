using Helix.App.Resources.Languages;
using Helix.Application.Abstractions.Connector;
using Helix.Application.Abstractions.Desktop;
using Helix.Application.Features.Drives.Queries;
using Helix.Domain.Drives;
using Microsoft.Extensions.Logging;

namespace Helix.App.Common;

internal static class FolderChooser
{
    public static async Task<string?> BrowseAsync()
    {
        try
        {
            FolderPick pick = await App.ServiceProvider.GetRequiredService<IFolderPicker>().PickAsync();

            return pick.IsSuccessful && !string.IsNullOrWhiteSpace(pick.Path) ? pick.Path : null;
        }
        catch (Exception ex)
        {
            AppLog.For<FolderPick>().LogWarning(ex, "The folder picker failed.");

            return null;
        }
    }

    public static async Task<string?> PickDriveAsync()
    {
        Result<List<Drive>> drives = await Task.Run(() => ScopedHandler.HandleAsync((GetDrives h) => h.Handle()));
        if (drives.IsFailure)
        {
            Services.Notifier.Error(drives.Error);
            return null;
        }

        INasConnector nasConnector = App.ServiceProvider.GetRequiredService<INasConnector>();

        List<(string Label, string Path)> live = await Task.Run(() =>
        {
            HashSet<string> letters = nasConnector.GetLiveLetters();

            return drives.Value
                .Where(drive => letters.Contains(drive.Letter))
                .OrderBy(drive => drive.Letter, StringComparer.OrdinalIgnoreCase)
                .Select(drive => ($"{drive.Letter}: {drive.Name}", nasConnector.GetMountPath(drive.Letter)))
                .ToList();
        });

        if (live.Count == 0)
        {
            Services.Notifier.Info(AppResources.FilesNoConnectedDrives);
            return null;
        }

        string choice = await Shell.Current.DisplayActionSheetAsync(
            AppResources.FilesChooseDrive,
            AppResources.Cancel,
            null,
            [.. live.Select(entry => entry.Label)]);

        return live.FirstOrDefault(entry => entry.Label == choice).Path;
    }
}
