using System.Globalization;
using System.Text.RegularExpressions;

namespace Helix.Infrastructure.NasSystems;

internal static partial class NasValues
{
    public static double? Number(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        string text = raw.Trim().TrimEnd('%').Trim();

        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) &&
               double.IsFinite(value)
            ? value
            : null;
    }

    public static long? Whole(string? raw) => Number(raw) is double value ? (long)Math.Round(value) : null;

    public static int? Int(string? raw) => Number(raw) is double value && value is >= int.MinValue and <= int.MaxValue
        ? (int)Math.Round(value)
        : null;

    public static long? Size(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        Match match = SizeRegex().Match(raw.Trim());
        if (!match.Success ||
            !double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
        {
            return null;
        }

        double factor = match.Groups[2].Value.ToUpperInvariant() switch
        {
            "" or "B" => 1d,
            "KB" or "K" => 1e3,
            "MB" or "M" => 1e6,
            "GB" or "G" => 1e9,
            "TB" or "T" => 1e12,
            "PB" or "P" => 1e15,
            "KIB" => 1024d,
            "MIB" => 1024d * 1024,
            "GIB" => 1024d * 1024 * 1024,
            "TIB" => 1024d * 1024 * 1024 * 1024,
            _ => double.NaN,
        };

        return double.IsNaN(factor) ? null : (long)Math.Round(value * factor);
    }

    public static string? Text(string? raw) => string.IsNullOrWhiteSpace(raw) ? null : raw.Trim();

    public static double? Positive(double? value) => value is > 0 ? value : null;

    [GeneratedRegex(@"^([0-9]+(?:\.[0-9]+)?)\s*([A-Za-z]*)$")]
    private static partial Regex SizeRegex();
}
