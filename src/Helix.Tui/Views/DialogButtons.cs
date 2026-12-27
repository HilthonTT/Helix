using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace Helix.Tui.Views;

internal static class DialogButtons
{
    public static Button AddButton(this Dialog dialog, string text, Action action, bool isDefault = false)
    {
        var button = new Button { Text = text, IsDefault = isDefault, ShadowStyle = ShadowStyles.None };

        button.Accepting += (_, e) =>
        {
            e.Handled = true;
            action();
        };

        dialog.AddButton(button);

        return button;
    }

    public static void AddCloseButton(this Dialog dialog) =>
        dialog.AddButton(AppResources.Close, dialog.RequestStop, isDefault: true);
}
