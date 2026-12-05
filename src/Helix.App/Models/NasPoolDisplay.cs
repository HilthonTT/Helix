using Helix.App.Resources.Languages;
using Helix.Application.Abstractions.NasSystems;
using Helix.Application.Core.NasSystems;
using System.Globalization;

namespace Helix.App.Models;

public sealed class NasPoolDisplay(NasPool pool)
{
    public string Name { get; } = pool.Name;

    public string Detail { get; } = string.Join(" · ", new[]
    {
        string.IsNullOrWhiteSpace(pool.Level) ? null : Level(pool.Level),
        pool.DiskCount is int disks ? string.Format(CultureInfo.CurrentCulture, AppResources.NasPoolDisks, disks) : null,
    }.Where(part => part is not null));

    public bool HasDetail => Detail.Length > 0;

    public string StateText { get; } = NasText.PoolState(pool.State);

    public string Tone { get; } = NasText.PoolTone(pool.State);

    public bool HasState { get; } = pool.State != NasPoolState.Unknown;

    public double UsedFraction { get; } = pool.TotalBytes <= 0 ? 0 : Math.Clamp((double)pool.UsedBytes / pool.TotalBytes, 0, 1);

    public string MeterKey { get; } = pool.TotalBytes > 0 && pool.UsedPercent >= NasHealth.PoolNearlyFullPercent ? "Warning" : "Accent";

    public string Usage { get; } = pool.TotalBytes <= 0
        ? string.Empty
        : string.Format(
            CultureInfo.CurrentCulture,
            AppResources.NasUsedOf,
            NasText.Bytes(pool.UsedBytes),
            NasText.Bytes(pool.TotalBytes),
            NasText.Percent(pool.UsedPercent));

    private static string Level(string level) => int.TryParse(level, NumberStyles.None, CultureInfo.InvariantCulture, out _)
        ? $"RAID {level}"
        : level.ToUpperInvariant();
}
