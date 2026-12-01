namespace Helix.Application.Features.Storage.Contracts;

public sealed record StorageFillReport(
    IReadOnlyList<StorageForecast> FillingSoon,
    IReadOnlySet<string> ForecastVolumeIds)
{
    public static readonly StorageFillReport Empty = new([], new HashSet<string>());
}
