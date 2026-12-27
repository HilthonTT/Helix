using Helix.Application.Abstractions.Storage;
using Helix.Domain.Drives;

namespace Helix.Tui.Models;

internal sealed record DriveRow(
    Guid Id,
    string Letter,
    string Name,
    string Host,
    bool Connected,
    bool CanWake,
    DateTime? LastConnectedOnUtc,
    string? Activity = null,
    string? Problem = null,
    VolumeUsage? Usage = null)
{
    private const int BarLength = 8;

    public string Label => $"{Name} ({Letter}:)";

    public string Status => this switch
    {
        { Activity: string activity } => activity,
        { Connected: true } => "● " + AppResources.Connected,
        { Problem: not null } => "▲ " + AppResources.StatusFailed,
        _ => "○ " + AppResources.Disconnected,
    };

    public string Storage
    {
        get
        {
            if (!Connected || Usage is null || Usage.TotalBytes <= 0)
            {
                return "–";
            }

            double used = StorageUsageHelper.Fraction(Usage.UsedBytes, Usage.TotalBytes);
            int filled = (int)Math.Round(used * BarLength);

            return $"{new string('█', filled)}{new string('░', BarLength - filled)} " +
                StorageUsageHelper.FormatCombined(Usage.UsedBytes, Usage.TotalBytes);
        }
    }

    public string Detail
    {
        get
        {
            if (Problem is not null && !Connected)
            {
                return $"{Letter}: {Problem}";
            }

            string last = LastConnectedOnUtc is DateTime utc
                ? string.Format(
                    AppResources.LastConnectedAt,
                    DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime().ToString("g", AppResources.Culture))
                : AppResources.NeverConnected;

            return $"{Label} · {Host} · {last}";
        }
    }

    public static DriveRow From(Drive drive, bool connected) => new(
        drive.Id,
        drive.Letter,
        drive.Name,
        drive.Host,
        connected,
        drive.MacAddress is not null,
        drive.LastConnectedOnUtc);
}
