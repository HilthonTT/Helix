namespace Helix.App.Controls;

internal static class PillLook
{
    public static string Apply(Border pill, string tone)
    {
        (string style, string color) = tone switch
        {
            Tones.Success => ("PillSuccess", "Success"),
            Tones.Warning => ("PillWarning", "Warning"),
            Tones.Danger => ("PillDanger", "Danger"),
            _ => ("PillNeutral", "TextMuted"),
        };

        if (Microsoft.Maui.Controls.Application.Current?.Resources.TryGetValue(style, out object? value) == true && value is Style resolved)
        {
            pill.Style = resolved;
        }

        return color;
    }
}
