using Helix.Application.Features.Storage.Contracts;
using Helix.Domain.Drives;
using Helix.Domain.Storage;

namespace Helix.Application.Core.Storage;

internal static class StorageForecaster
{
    public const int WindowDays = 30;

    public const int StaleAfterDays = 3;

    public static List<StorageForecast> Forecast(
        IReadOnlyCollection<StorageSample> samples,
        IReadOnlyCollection<Drive> drives,
        DateOnly today)
    {
        if (samples.Count == 0)
        {
            return [];
        }

        Dictionary<string, string> namesByLetter = drives
            .GroupBy(d => d.Letter, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Name, StringComparer.OrdinalIgnoreCase);

        List<StorageForecast> forecasts = [];

        foreach (IGrouping<string, StorageSample> volume in samples.GroupBy(s => s.VolumeId, StringComparer.Ordinal))
        {
            StorageSample latest = volume.MaxBy(s => s.Day)!;

            if (today.DayNumber - latest.Day.DayNumber > StaleAfterDays)
            {
                continue;
            }

            double? bytesPerDay = StorageTrend.BytesPerDay([.. volume.Select(s => (s.Day, s.FreeBytes))]);

            forecasts.Add(new StorageForecast(
                volume.Key,
                [.. latest.Letters
                    .Split(",", StringSplitOptions.RemoveEmptyEntries)
                    .Select(letter => namesByLetter.TryGetValue(letter, out string? name) ? name : letter)],
                latest.TotalBytes,
                latest.FreeBytes,
                bytesPerDay,
                StorageTrend.DaysUntilFull(latest.FreeBytes, bytesPerDay)));
        }

        return [.. forecasts.OrderBy(f => f.DaysUntilFull ?? int.MaxValue)];
    }
}
