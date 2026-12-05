namespace Helix.Application.Abstractions.NasSystems;

public sealed record NasDisk(
    string Slot,
    string? Model,
    string? Serial,
    NasDiskKind Kind,
    long? SizeBytes,
    NasDiskState State,
    double? TemperatureCelsius,
    long? PowerOnHours,
    bool? IsSleeping);
