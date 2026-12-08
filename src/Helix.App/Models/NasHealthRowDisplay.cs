using Helix.App.Resources.Languages;
using Helix.Application.Features.NasSystems.Contracts;
using System.Globalization;

namespace Helix.App.Models;

public sealed class NasHealthRowDisplay(NasSystemHealth health)
{
    public Guid Id { get; } = health.NasSystemId;

    public string Name { get; } = health.Name;

    public bool IsReachable { get; } = health.IsReachable;

    public string Summary { get; } = health.Status is { } status
        ? string.Join(" · ", new[]
        {
            $"{AppResources.NasCpu} {NasText.Percent(status.CpuPercent)}",
            $"{AppResources.NasMemoryShort} {NasText.Percent(status.EffectiveMemoryPercent)}",
            HottestDisk(health) is double hottest ? NasText.Temperature(hottest) : null,
        }.Where(part => part is not null))
        : ErrorText.For(health.Error ?? Error.None);

    public string StatusText { get; } = !health.IsReachable
        ? AppResources.NasHealthOffline
        : health.Issues.Count switch
        {
            0 => AppResources.NasHealthOk,
            1 => AppResources.NasHealthOneIssue,
            int count => string.Format(CultureInfo.CurrentCulture, AppResources.NasHealthIssueCount, count),
        };

    public string Tone { get; } = !health.IsReachable
        ? Tones.Neutral
        : health.Issues.Any(issue => issue.Severity == Helix.Application.Core.NasSystems.NasIssueSeverity.Critical)
            ? Tones.Danger
            : health.Issues.Count > 0 ? Tones.Warning : Tones.Success;

    public string FirstIssue { get; } = health.Issues.Count > 0 ? NasText.Issue(health.Issues[0]) : string.Empty;

    public bool HasIssue => FirstIssue.Length > 0;

    public string Subtitle { get; } = health.Status is { } detail
        ? string.Join(" · ", new[] { detail.Model, detail.OsVersion }.Where(part => !string.IsNullOrWhiteSpace(part)))
        : string.Empty;

    public double CpuFraction { get; } = Fraction(health.Status?.CpuPercent);

    public string CpuText { get; } = Number(health.Status?.CpuPercent);

    public double MemoryFraction { get; } = Fraction(health.Status?.EffectiveMemoryPercent);

    public string MemoryText { get; } = Number(health.Status?.EffectiveMemoryPercent);

    public string DownloadText { get; } = NasText.Rate(health.Status?.DownloadBytesPerSecond);

    public string UploadText { get; } = NasText.Rate(health.Status?.UploadBytesPerSecond);

    public double StorageFraction { get; } = health.Status is { Pools.Count: > 0 } pools && pools.Pools.Sum(pool => pool.TotalBytes) > 0
        ? Math.Clamp((double)pools.Pools.Sum(pool => pool.UsedBytes) / pools.Pools.Sum(pool => pool.TotalBytes), 0, 1)
        : 0;

    public string StorageUsed { get; } = health.Status is { Pools.Count: > 0 } used
        ? NasText.Bytes(used.Pools.Sum(pool => pool.UsedBytes))
        : "–";

    public string StorageTotal { get; } = health.Status is { Pools.Count: > 0 } capacity
        ? $"/ {NasText.Bytes(capacity.Pools.Sum(pool => pool.TotalBytes))}"
        : string.Empty;

    public string StorageShare => NasText.Percent(StorageFraction * 100);

    public string StorageMeterKey => StorageFraction switch
    {
        >= 0.9 => "Danger",
        >= 0.8 => "Warning",
        _ => "Series1",
    };

    public IReadOnlyList<Helix.App.Controls.ChartSegment> CpuGauge =>
        [new(CpuFraction, GaugeKey(CpuFraction), AppResources.NasCpu)];

    public IReadOnlyList<Helix.App.Controls.ChartSegment> MemoryGauge =>
        [new(MemoryFraction, GaugeKey(MemoryFraction), AppResources.NasMemoryShort)];

    private static double Fraction(double? percent) =>
        percent is double value && !double.IsNaN(value) ? Math.Clamp(value / 100, 0, 1) : 0;

    private static string Number(double? percent) =>
        percent is double value ? Math.Round(value).ToString(CultureInfo.CurrentCulture) : "–";

    private static string GaugeKey(double fraction) => fraction switch
    {
        >= 0.9 => "Danger",
        >= 0.75 => "Warning",
        _ => "Series1",
    };

    private static double? HottestDisk(NasSystemHealth health) =>
        health.Status!.Disks.Max(disk => disk.TemperatureCelsius);
}
