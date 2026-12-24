namespace Helix.App.Common;

public static class StorageUsageHelper
{
    private const double BytesToTB = 1.0 / (1024.0 * 1024.0 * 1024.0 * 1024.0);

    private const double NearlyFull = 0.8;

    private const double Full = 0.9;

    public static double Fraction(long usedBytes, long totalBytes) =>
        totalBytes <= 0 ? 0 : Math.Clamp((double)usedBytes / totalBytes, 0, 1);

    public static string FillKey(double fraction) => fraction switch
    {
        >= Full => "Danger",
        >= NearlyFull => "Warning",
        _ => "Series1",
    };

    public static string FormatCombined(long usedBytes, long totalBytes, string fallback = "0 TB")
    {
        if (totalBytes <= 0)
        {
            return fallback;
        }

        double total = totalBytes * BytesToTB;
        double used = Math.Max(0, usedBytes * BytesToTB);

        return $"{used:F1} / {total:F1} TB";
    }

    public static string FormatUsedOf(long usedBytes, long totalBytes, string usedOfFormat)
    {
        double total = totalBytes * BytesToTB;
        double used = Math.Max(0, usedBytes * BytesToTB);

        return string.Format(usedOfFormat, used.ToString("F1"), total.ToString("F1"));
    }
}
