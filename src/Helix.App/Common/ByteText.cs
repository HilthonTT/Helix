using System.Globalization;

namespace Helix.App.Common;

public static class ByteText
{
    private static readonly string[] Units = ["B", "KB", "MB", "GB", "TB", "PB"];

    public static string Format(long bytes)
    {
        double value = Math.Max(0, bytes);
        int unit = 0;

        while (value >= 1024 && unit < Units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        string number = unit == 0
            ? value.ToString("F0", CultureInfo.CurrentCulture)
            : value.ToString(value >= 100 ? "F0" : "F1", CultureInfo.CurrentCulture);

        return $"{number} {Units[unit]}";
    }
}
