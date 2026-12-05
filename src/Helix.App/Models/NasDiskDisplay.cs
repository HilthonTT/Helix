using Helix.App.Resources.Languages;
using Helix.Application.Abstractions.NasSystems;
using Helix.Application.Core.NasSystems;
using System.Globalization;

namespace Helix.App.Models;

public sealed class NasDiskDisplay(NasDisk disk)
{
    public string Title { get; } = NasText.DiskTitle(disk.Slot);

    public string Model { get; } = disk.Model ?? string.Empty;

    public string Detail { get; } = string.Join(" · ", new[]
    {
        disk.SizeBytes is long size and > 0 ? NasText.Bytes(size) : null,
        NasText.DiskKind(disk.Kind) is { Length: > 0 } kind ? kind : null,
        disk.PowerOnHours is long hours and > 0
            ? string.Format(CultureInfo.CurrentCulture, AppResources.NasPowerOnHours, hours.ToString("N0", CultureInfo.CurrentCulture))
            : null,
    }.Where(part => part is not null));

    public string Temperature { get; } = disk.TemperatureCelsius is null ? string.Empty : NasText.Temperature(disk.TemperatureCelsius);

    public bool HasTemperature => Temperature.Length > 0;

    public bool IsHot { get; } = disk.TemperatureCelsius >= NasHealth.DiskHotCelsius;

    public string StateText { get; } = NasText.DiskState(disk.State);

    public string Tone { get; } = NasText.DiskTone(disk.State);

    public bool HasState { get; } = disk.State != NasDiskState.Unknown;

    public bool IsSleeping { get; } = disk.IsSleeping == true;
}
