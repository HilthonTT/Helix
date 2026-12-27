using Terminal.Gui.Drawing;
using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace Helix.Tui.Views;

internal sealed class KeysDialog : Dialog
{
    public KeysDialog()
    {
        Title = AppResources.TuiKeys;
        BorderStyle = LineStyle.Rounded;
        ShadowStyle = ShadowStyles.None;

        (string Key, string Text)[] keys =
        [
            ("Enter", $"{AppResources.Connect} / {AppResources.Disconnect}"),
            ("C", AppResources.Connect),
            ("D", AppResources.Disconnect),
            ("Shift+C", AppResources.ConnectAll),
            ("Shift+D", AppResources.DisconnectAll),
            ("G", AppResources.DriveGroups),
            ("N", AppResources.AddDrive),
            ("Del", AppResources.DeleteDrive),
            ("I", AppResources.DiagnoseDrive),
            ("W", AppResources.WakeDrive),
            ("O", AppResources.OpenInFileManager),
            ("L", AppResources.Auditlogs),
            ("R", AppResources.TuiRefresh),
            ("X", AppResources.Logout),
            ("Q", AppResources.TuiQuit),
        ];

        Add(new Label
        {
            X = 1,
            Y = 1,
            Text = string.Join('\n', keys.Select(entry => $"{entry.Key,-9}{entry.Text}")),
        });

        this.AddCloseButton();
    }
}
