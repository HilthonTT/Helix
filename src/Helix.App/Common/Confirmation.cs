using Helix.App.Services;

namespace Helix.App.Common;

internal static class Confirmation
{
    public static async Task<bool> AskAsync(string title, string message, string accept, string cancel)
    {
        bool confirmed = await Shell.Current.DisplayAlertAsync(title, message, accept, cancel);

        return confirmed && !IdleLockService.ScreenLocked;
    }
}
