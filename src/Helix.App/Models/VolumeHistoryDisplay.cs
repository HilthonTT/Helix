using Helix.App.Controls;
using Helix.App.Resources.Languages;
using Helix.Application.Features.Storage.Contracts;
using System.Globalization;

namespace Helix.App.Models;

public sealed class VolumeHistoryDisplay
{
    private const double BytesPerGigabyte = 1_000_000_000d;

    private const int MinimumForecastDays = 7;

    private readonly VolumeHistory _volume;

    public VolumeHistoryDisplay(VolumeHistory volume)
    {
        _volume = volume;
        Points = [.. volume.Points.Select(Describe)];
        Forecast = Project(volume);
    }

    public string Title => string.Join(", ", _volume.DriveNames);

    public string Usage => StorageUsageHelper.FormatCombined(
        _volume.TotalBytes - _volume.FreeBytes,
        _volume.TotalBytes);

    public string UsedPercent => _volume.TotalBytes <= 0
        ? string.Empty
        : string.Format(
            CultureInfo.CurrentCulture,
            AppResources.StorageUsedPercent,
            Math.Round(100d * (_volume.TotalBytes - _volume.FreeBytes) / _volume.TotalBytes));

    public string Trend => (_volume.BytesPerDay, _volume.DaysUntilFull) switch
    {
        (null, _) => AppResources.StorageTrendNotEnoughHistory,
        (double rate, int days) when rate < 0 => days switch
        {
            < 1 => AppResources.StorageFullWithinADay,
            < 60 => string.Format(AppResources.StorageFullInDays, days),
            _ => string.Format(AppResources.StorageFullInMonths, (int)Math.Round(days / 30.0)),
        },
        (double rate, _) when rate < 0 => string.Format(
            AppResources.StorageTrendShrinking,
            (-rate / BytesPerGigabyte).ToString("F1", CultureInfo.CurrentCulture)),
        _ => AppResources.StorageTrendSteady,
    };

    public bool IsFillingUp => _volume.DaysUntilFull is not null;

    public string Span => _volume.Points.Count == 0
        ? string.Empty
        : string.Format(
            AppResources.StorageHistorySpan,
            _volume.Points[0].Day.ToString("d", CultureInfo.CurrentCulture),
            _volume.Points[^1].Day.ToString("d", CultureInfo.CurrentCulture),
            _volume.Points.Count);

    public IReadOnlyList<ChartPoint> Points { get; }

    public ChartPoint? Forecast { get; }

    private static ChartPoint Describe(StoragePoint point)
    {
        long usedBytes = point.TotalBytes - point.FreeBytes;
        double fraction = StorageUsageHelper.Fraction(usedBytes, point.TotalBytes);

        return new ChartPoint(
            point.Day,
            fraction,
            string.Join(
                Environment.NewLine,
                point.Day.ToString("D", CultureInfo.CurrentCulture),
                $"{fraction.ToString("P0", CultureInfo.CurrentCulture)} · {StorageUsageHelper.FormatCombined(usedBytes, point.TotalBytes)}"));
    }

    private ChartPoint? Project(VolumeHistory volume)
    {
        if (volume is not { Points.Count: > 0, BytesPerDay: double rate and < 0, DaysUntilFull: int daysUntilFull })
        {
            return null;
        }

        StoragePoint last = volume.Points[^1];

        int shownDays = last.Day.DayNumber - volume.Points[0].Day.DayNumber;
        int days = Math.Min(daysUntilFull, Math.Max(MinimumForecastDays, shownDays / 3));

        if (days < 1)
        {
            return null;
        }

        long usedBytes = last.TotalBytes - last.FreeBytes + (long)(-rate * days);

        return new ChartPoint(last.Day.AddDays(days), StorageUsageHelper.Fraction(usedBytes, last.TotalBytes), Trend);
    }
}
