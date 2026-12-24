using CommunityToolkit.Mvvm.ComponentModel;
using Helix.App.Icons;
using Helix.App.Resources.Languages;
using Helix.Application.Abstractions.Connector;
using Helix.Application.Abstractions.Storage;
using Helix.Domain.Drives;

namespace Helix.App.Models;

internal sealed partial class DriveDisplay : ObservableObject
{
    [ObservableProperty]
    public partial Guid Id { get; set; }

    [ObservableProperty]
    public partial string Letter { get; set; }

    [ObservableProperty]
    public partial string Name { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Subtitle))]
    public partial string Host { get; set; }

    public string? RemoteHost { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Subtitle))]
    [NotifyPropertyChangedFor(nameof(UsesCredentials))]
    public partial DriveProtocol Protocol { get; set; }

    public bool UsesCredentials => Protocol.UsesCredentials();

    public int? Port { get; set; }

    private string HostLabel => Protocol == DriveProtocol.Smb
        ? Host
        : $"{Host} · {DriveProtocolText.ShortName(Protocol)}";

    [ObservableProperty]
    public partial string StorageUsage { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UsageKey))]
    public partial double UsedFraction { get; set; }

    [ObservableProperty]
    public partial bool HasUsage { get; set; }

    public string UsageKey => StorageUsageHelper.FillKey(UsedFraction);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LastConnected))]
    [NotifyPropertyChangedFor(nameof(Subtitle))]
    public partial DateTime? LastConnectedOnUtc { get; set; }

    public string LastConnected => LastConnectedOnUtc is null
        ? AppResources.NeverConnected
        : string.Format(
            AppResources.LastConnectedAt,
            LastConnectedOnUtc.Value.ToLocalTime().ToString("g"));

    public string Subtitle => string.IsNullOrWhiteSpace(Host)
        ? LastConnected
        : $"{HostLabel} · {LastConnected}";

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    [ObservableProperty]
    public partial bool CanWake { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    [NotifyPropertyChangedFor(nameof(StatusGlyph))]
    [NotifyPropertyChangedFor(nameof(StatusTone))]
    [NotifyPropertyChangedFor(nameof(StatusHint))]
    [NotifyPropertyChangedFor(nameof(ToggleConnectText))]
    public partial bool Connected { get; set; }

    public string ToggleConnectText => Connected ? AppResources.Disconnect : AppResources.Connect;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    [NotifyPropertyChangedFor(nameof(StatusGlyph))]
    [NotifyPropertyChangedFor(nameof(StatusTone))]
    [NotifyPropertyChangedFor(nameof(StatusHint))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    [NotifyPropertyChangedFor(nameof(StatusGlyph))]
    [NotifyPropertyChangedFor(nameof(StatusTone))]
    [NotifyPropertyChangedFor(nameof(StatusHint))]
    public partial DriveOfflineReason OfflineReason { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusHint))]
    public partial string OfflineDetail { get; set; }

    public bool IsNotBusy => !IsBusy;

    public string StatusText => (IsBusy, Connected, OfflineReason) switch
    {
        (true, _, _) => _busyText,
        (_, true, _) => AppResources.Connected,
        (_, _, DriveOfflineReason.HostUnreachable) => AppResources.StatusUnreachable,
        (_, _, DriveOfflineReason.Refused) => AppResources.StatusFailed,
        (_, _, DriveOfflineReason.AwayFromHome) => AppResources.StatusAway,
        (_, _, DriveOfflineReason.Dropped) => AppResources.StatusDropped,
        _ => AppResources.Disconnected,
    };

    public string StatusGlyph => (Connected, OfflineReason) switch
    {
        (false, DriveOfflineReason.Refused) => IconFont.ExclamationCircle,
        (false, DriveOfflineReason.AwayFromHome) => IconFont.MapMarkerAlt,
        (false, DriveOfflineReason.Dropped) => IconFont.Unlink,
        _ => IconFont.Circle,
    };

    public string StatusTone => (IsBusy, Connected, OfflineReason) switch
    {
        (true, _, _) => Tones.Neutral,
        (_, true, _) => Tones.Success,
        (_, _, DriveOfflineReason.HostUnreachable) => Tones.Warning,
        (_, _, DriveOfflineReason.Refused or DriveOfflineReason.Dropped) => Tones.Danger,
        _ => Tones.Neutral,
    };

    public string? StatusHint => (IsBusy, Connected, OfflineReason) switch
    {
        (true, _, _) => null,
        (_, true, _) => AppResources.Disconnect,
        (_, _, DriveOfflineReason.Unknown) => AppResources.Connect,
        _ => OfflineDetail,
    };

    public bool NeedsAttention => !Connected && OfflineReason
        is DriveOfflineReason.Dropped
        or DriveOfflineReason.Refused
        or DriveOfflineReason.HostUnreachable;

    public override string ToString() => $"{Letter}: {Name}";

    public void ShowUsage(VolumeUsage volume)
    {
        StorageUsage = StorageUsageHelper.FormatUsedOf(
            volume.UsedBytes,
            volume.TotalBytes,
            AppResources.StorageUsedOf);
        UsedFraction = StorageUsageHelper.Fraction(volume.UsedBytes, volume.TotalBytes);
        HasUsage = volume.TotalBytes > 0;
    }

    public void ClearUsage()
    {
        StorageUsage = AppResources.DriveNotReady;
        UsedFraction = 0;
        HasUsage = false;
    }

    public void RefreshLocalizedText()
    {
        OnPropertyChanged(nameof(LastConnected));
        OnPropertyChanged(nameof(Subtitle));
        OnPropertyChanged(nameof(ToggleConnectText));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(StatusHint));

        if (OfflineReason == DriveOfflineReason.HostUnreachable)
        {
            OfflineDetail = AppResources.StatusUnreachableHint;
        }
        else if (OfflineReason == DriveOfflineReason.AwayFromHome)
        {
            OfflineDetail = AppResources.StatusAwayHint;
        }
        else if (OfflineReason == DriveOfflineReason.Dropped)
        {
            OfflineDetail = AppResources.StatusDroppedHint;
        }
    }

    public void MarkDropped()
    {
        Connected = false;

        MarkOffline(DriveOfflineReason.Dropped, AppResources.StatusDroppedHint);
    }

    public void MarkOffline(DriveOfflineReason reason, string detail)
    {
        OfflineReason = reason;
        OfflineDetail = detail;
    }

    public void MarkOffline(Error error)
    {
        if (Connected)
        {
            return;
        }

        if (error.Code == DriveErrors.HostUnreachableCode)
        {
            MarkOffline(DriveOfflineReason.HostUnreachable, AppResources.StatusUnreachableHint);

            return;
        }

        if (error.Code == DriveErrors.AwayFromHomeNetworkCode)
        {
            MarkOffline(DriveOfflineReason.AwayFromHome, AppResources.StatusAwayHint);

            return;
        }

        MarkOffline(DriveOfflineReason.Refused, ErrorText.For(error));
    }

    partial void OnConnectedChanged(bool value)
    {
        if (value)
        {
            MarkOffline(DriveOfflineReason.Unknown, string.Empty);
        }
    }

    private string _busyText = string.Empty;

    partial void OnIsBusyChanging(bool value)
    {
        if (value)
        {
            _busyText = Connected ? AppResources.Disconnecting : AppResources.Connecting;
        }
    }

    public DriveDisplay(Drive drive)
        : this()
    {
        Id = drive.Id;
        Letter = drive.Letter;
        Name = drive.Name;
        Host = drive.Host;
        RemoteHost = drive.RemoteHost;
        Protocol = drive.Protocol;
        Port = drive.Port;
        LastConnectedOnUtc = drive.LastConnectedOnUtc;
        CanWake = drive.MacAddress is not null;
    }

    public DriveDisplay(UpdateDriveModel updateDrive)
        : this()
    {
        Id = updateDrive.Id;
        Letter = updateDrive.Letter;
        Name = updateDrive.Name;
        Host = updateDrive.Host;
        RemoteHost = string.IsNullOrWhiteSpace(updateDrive.RemoteHost) ? null : updateDrive.RemoteHost.Trim();
        Protocol = updateDrive.Protocol;
        Port = DriveProtocols.PortFor(updateDrive.Protocol, updateDrive.PortNumber);
        CanWake = MacAddresses.IsValid(updateDrive.MacAddress);
    }

    public bool IsUp(INasConnector nasConnector, HashSet<string> liveLetters) =>
        CanProbe && liveLetters.Contains(Letter) && nasConnector.IsLiveFrom(Probe());

    public bool IsMapped(INasConnector nasConnector, HashSet<string> presentLetters) =>
        CanProbe && presentLetters.Contains(Letter) && nasConnector.IsMountedFrom(Probe());

    private bool CanProbe =>
        Letter?.Trim().Length == 1 && !string.IsNullOrWhiteSpace(Host) && !string.IsNullOrWhiteSpace(Name);

    private static readonly Guid ProbeOwner = Guid.NewGuid();

    private Drive Probe()
    {
        var probe = Drive.Create(ProbeOwner, Letter, Host, Name, "-", "-", protocol: Protocol, port: Port);
        probe.ReachAwayAt(RemoteHost);

        return probe;
    }

    public DriveDisplay()
    {
        Id = Guid.Empty;
        Letter = string.Empty;
        Name = string.Empty;
        Host = string.Empty;
        StorageUsage = string.Empty;
        OfflineDetail = string.Empty;
    }
}
