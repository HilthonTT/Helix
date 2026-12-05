namespace Helix.Application.Abstractions.NasSystems;

public sealed record NasFirmware(string? InstalledVersion, string? AvailableVersion)
{
    public bool UpdateAvailable =>
        !string.IsNullOrWhiteSpace(AvailableVersion) &&
        !string.Equals(AvailableVersion.Trim(), InstalledVersion?.Trim(), StringComparison.OrdinalIgnoreCase);
}
