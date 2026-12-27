namespace Helix.App.Theming;

public sealed record ThemePalette(
    bool IsDark,
    Color Canvas,
    Color Surface,
    Color SurfaceAlt,
    Color SurfaceHover,
    Color Border,
    Color BorderStrong,
    Color Text,
    Color TextMuted,
    Color TextFaint,
    Color Success,
    Color Danger,
    Color Warning,
    Color Accent,
    Color AccentHover,
    Color AccentPressed,
    Color AccentText,
    Color AccentSoft,
    string? Art = null)
{
    public string LogoFile => ArtFile("helix_logo");

    public string BrandBackgroundFile => ArtFile("brand_background");

    public string BrandHelixFile => ArtFile("brand_helix");

    public Color SurfaceRaised => IsDark ? SurfaceAlt : Surface;

    public Color BorderControl => IsDark ? Border : BorderStrong;

    public float AccentWashAlpha => IsDark ? 0.14f : 0.086f;

    public float StatusWashAlpha => IsDark ? 0.15f : 0.12f;

    public IReadOnlyList<Color> Series => IsDark ? DarkSeries : LightSeries;

    private string ArtFile(string name) => Art is null ? $"{name}.png" : $"{name}_{Art}.png";

    private static readonly Color[] LightSeries =
    [
        Color.FromArgb("#257DE0"),
        Color.FromArgb("#F47230"),
        Color.FromArgb("#00B894"),
        Color.FromArgb("#6A4CE2"),
        Color.FromArgb("#EE7FAC"),
    ];

    private static readonly Color[] DarkSeries =
    [
        Color.FromArgb("#338CED"),
        Color.FromArgb("#E76624"),
        Color.FromArgb("#00A888"),
        Color.FromArgb("#9887EF"),
        Color.FromArgb("#E24D8B"),
    ];
}
