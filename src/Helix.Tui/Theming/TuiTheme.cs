using Terminal.Gui.Configuration;
using Terminal.Gui.Drawing;
using Attribute = Terminal.Gui.Drawing.Attribute;

namespace Helix.Tui.Theming;

internal static class TuiTheme
{
    public static readonly Color Canvas = new("#0E1116");
    public static readonly Color Surface = new("#151A21");
    public static readonly Color Field = new("#252D38");
    public static readonly Color Text = new("#F0F3F7");
    public static readonly Color Muted = new("#A7B1BF");
    public static readonly Color Faint = new("#8390A0");
    public static readonly Color Accent = new("#2F6BE8");
    public static readonly Color AccentText = new("#82AEFF");
    public static readonly Color Success = new("#46BE86");
    public static readonly Color Warning = new("#E3A63B");
    public static readonly Color Danger = new("#F27E7A");

    private static readonly Color OnAccent = new("#FFFFFF");

    private const string Overrides = """
        {
          "Glyphs": {
            "LeftBracket": "[",
            "RightBracket": "]",
            "CheckStateChecked": "■",
            "CheckStateUnChecked": "□"
          },
          "Button": { "DefaultShadow": "None" },
          "Dialog": { "DefaultShadow": "None", "DefaultBorderStyle": "Rounded" },
          "MessageBox": { "DefaultBorderStyle": "Rounded" }
        }
        """;

    public static Scheme Header { get; } = HeaderScheme();

    public static void Apply()
    {
        TuiConfigurationBuilder.Shared.RuntimeConfig = Overrides;
        TuiConfigurationBuilder.Shared.ApplyToStaticFacades();

        SchemeManager.AddScheme(nameof(Schemes.Base), On(Canvas, Text));
        SchemeManager.AddScheme(nameof(Schemes.Dialog), On(Surface, Text));
        SchemeManager.AddScheme(nameof(Schemes.Menu), On(Surface, Muted));
        SchemeManager.AddScheme(nameof(Schemes.Error), On(Surface, Text));
        SchemeManager.AddScheme(nameof(Schemes.Accent), On(Surface, AccentText));
    }

    public static Scheme Colored(Color foreground, Color? background = null) => On(background ?? Canvas, foreground);

    public static Scheme Cell(Scheme row, Color foreground) => new(row)
    {
        Normal = new Attribute(foreground, row.Normal.Background),
    };

    private static Scheme HeaderScheme()
    {
        var header = new Attribute(Muted, Canvas);

        return new Scheme(On(Canvas, Muted)) { Focus = header, HotFocus = header, Active = header, HotActive = header };
    }

    private static Scheme On(Color background, Color foreground) => new()
    {
        Normal = new Attribute(foreground, background),
        HotNormal = new Attribute(AccentText, background),
        Focus = new Attribute(OnAccent, Accent),
        HotFocus = new Attribute(OnAccent, Accent),
        Active = new Attribute(OnAccent, Accent),
        HotActive = new Attribute(OnAccent, Accent),
        Highlight = new Attribute(OnAccent, Accent),
        Editable = new Attribute(Text, Field),
        ReadOnly = new Attribute(Muted, Field),
        Disabled = new Attribute(Faint, background),
    };
}
