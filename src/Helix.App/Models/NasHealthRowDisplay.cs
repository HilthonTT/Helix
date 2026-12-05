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

    private static double? HottestDisk(NasSystemHealth health) =>
        health.Status!.Disks.Max(disk => disk.TemperatureCelsius);
}
