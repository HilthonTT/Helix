#if WINDOWS
using WindowsTransfer = Windows.ApplicationModel.DataTransfer;
#elif MACCATALYST
using Foundation;
using UIKit;
#endif

namespace Helix.App.Common;

internal static class SecretClipboard
{
    public static Task CopyAsync(string secret)
    {
#if WINDOWS
        var package = new WindowsTransfer.DataPackage();
        package.SetText(secret);

        var options = new WindowsTransfer.ClipboardContentOptions
        {
            IsAllowedInHistory = false,
            IsRoamable = false,
        };

        if (!WindowsTransfer.Clipboard.SetContentWithOptions(package, options))
        {
            throw new InvalidOperationException("The clipboard refused the text.");
        }

        WindowsTransfer.Clipboard.Flush();

        return Task.CompletedTask;
#elif MACCATALYST
        var item = new NSDictionary<NSString, NSObject>(new NSString("public.utf8-plain-text"), new NSString(secret));

        UIPasteboard.General.SetItems([item], new UIPasteboardOptions { LocalOnly = true });

        return Task.CompletedTask;
#else
        return Clipboard.Default.SetTextAsync(secret);
#endif
    }
}
