using Helix.App.Controls;
using Helix.App.Resources.Languages;
using Helix.Application.Features.Auditlogs.Contracts;
using System.Globalization;

namespace Helix.App.Models;

public sealed class DropPatternDisplay
{
    private const int HoursPerDay = 24;
    private const int HoursPerLabel = 3;

    public DropPatternDisplay(DropPattern pattern)
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        DateTimeFormatInfo format = culture.DateTimeFormat;

        DayOfWeek[] days = [.. Enumerable.Range(0, 7).Select(offset => (DayOfWeek)(((int)format.FirstDayOfWeek + offset) % 7))];

        Window = string.Format(culture, AppResources.PastDays, pattern.WindowDays);
        RowLabels = [.. days.Select(format.GetAbbreviatedDayName)];
        ColumnLabels = [.. Enumerable.Range(0, HoursPerDay).Select(hour => hour % HoursPerLabel == 0 ? TimeOf(hour) : string.Empty)];
        Cells = [.. days.SelectMany(day => Enumerable.Range(0, HoursPerDay).Select(hour => CellFor(pattern, day, hour)))];

        Peak = pattern.Peak is { } peak
            ? string.Format(culture, AppResources.DropPatternPeak, format.GetDayName(peak.Day), TimeOf(peak.Hour))
            : string.Empty;
    }

    public string Window { get; }

    public IReadOnlyList<string> RowLabels { get; }

    public IReadOnlyList<string> ColumnLabels { get; }

    public IReadOnlyList<ChartCell> Cells { get; }

    public string Peak { get; }

    public bool HasPeak => Peak.Length > 0;

    private static ChartCell CellFor(DropPattern pattern, DayOfWeek day, int hour)
    {
        int count = pattern.Count(day, hour);
        string name = CultureInfo.CurrentCulture.DateTimeFormat.GetDayName(day);

        return new ChartCell(
            count,
            $"{name}, {TimeOf(hour)} – {TimeOf((hour + 1) % HoursPerDay)}{Environment.NewLine}{AppResources.Drops}: {count.ToString(CultureInfo.CurrentCulture)}");
    }

    private static string TimeOf(int hour) => new TimeOnly(hour, 0).ToString("t", CultureInfo.CurrentCulture);
}
