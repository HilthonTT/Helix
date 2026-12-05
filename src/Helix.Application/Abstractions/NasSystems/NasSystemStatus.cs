namespace Helix.Application.Abstractions.NasSystems;

public sealed record NasSystemStatus
{
    public string? Model { get; init; }

    public string? Serial { get; init; }

    public string? DeviceName { get; init; }

    public string? OsVersion { get; init; }

    public string? CpuModel { get; init; }

    public TimeSpan? Uptime { get; init; }

    public double? CpuPercent { get; init; }

    public double? CpuTemperatureCelsius { get; init; }

    public double? SystemTemperatureCelsius { get; init; }

    public long? MemoryTotalBytes { get; init; }

    public long? MemoryUsedBytes { get; init; }

    public double? MemoryPercent { get; init; }

    public double? UploadBytesPerSecond { get; init; }

    public double? DownloadBytesPerSecond { get; init; }

    public IReadOnlyList<NasPool> Pools { get; init; } = [];

    public IReadOnlyList<NasDisk> Disks { get; init; } = [];

    public IReadOnlyList<NasFan> Fans { get; init; } = [];

    public NasUps? Ups { get; init; }

    public NasFirmware? Firmware { get; init; }

    public double? EffectiveMemoryPercent => MemoryPercent ?? (MemoryTotalBytes is > 0 && MemoryUsedBytes is long used
        ? 100d * used / MemoryTotalBytes.Value
        : null);
}
