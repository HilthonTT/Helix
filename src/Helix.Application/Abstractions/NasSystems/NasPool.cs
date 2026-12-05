namespace Helix.Application.Abstractions.NasSystems;

public sealed record NasPool(
    string Name,
    string? Level,
    NasPoolState State,
    long TotalBytes,
    long UsedBytes,
    int? DiskCount)
{
    public double UsedPercent => TotalBytes <= 0 ? 0 : 100d * UsedBytes / TotalBytes;
}
