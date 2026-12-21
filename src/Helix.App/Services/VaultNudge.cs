using Helix.App.Resources.Languages;
using Helix.Application.Abstractions.Authentication;
using Helix.Application.Core.Security;
using Helix.Application.Features.Drives.Queries;
using Helix.Domain.Drives;

namespace Helix.App.Services;

internal static class VaultNudge
{
    private const string ExportedKey = "vault-exported-";

    private const string RemindedKey = "vault-reminded-";

    public static void RecordExport() => Store(ExportedKey);

    public static async Task ShowIfDueAsync()
    {
        Result<List<Drive>> drives = await Task.Run(() => ScopedHandler.HandleAsync((GetDrives h) => h.Handle()));

        if (drives.IsFailure || !VaultReminder.IsDue(DateTime.UtcNow, Read(ExportedKey), Read(RemindedKey), drives.Value.Count))
        {
            return;
        }

        Notifier.Info(AppResources.VaultExportNudge);

        Store(RemindedKey);
    }

    private static void Store(string key) => Preferences.Default.Set(ForUser(key), DateTime.UtcNow);

    private static DateTime? Read(string key)
    {
        DateTime stored = Preferences.Default.Get(ForUser(key), DateTime.MinValue);

        return stored == DateTime.MinValue ? null : stored;
    }

    private static string ForUser(string key) =>
        key + App.ServiceProvider.GetRequiredService<ILoggedInUser>().UserId.ToString("N");
}
