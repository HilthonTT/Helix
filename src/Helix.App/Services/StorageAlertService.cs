using CommunityToolkit.Mvvm.Messaging;
using Helix.App.Messaging.Storage;
using Helix.App.Resources.Languages;
using Helix.Application.Features.Storage.Commands;
using Helix.Application.Features.Storage.Contracts;
using Helix.Application.Features.Storage.Queries;
using Microsoft.Extensions.Logging;

namespace Helix.App.Services;

internal sealed class StorageAlertService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(15);

    private static readonly TimeSpan FirstCheckDelay = TimeSpan.FromMinutes(1);

    private static readonly TimeSpan RecordInterval = TimeSpan.FromHours(6);

    private readonly TrayIconService _tray;
    private readonly ILogger<StorageAlertService> _logger;
    private readonly Lock _gate = new();

    private readonly HashSet<string> _warned = [];

    private readonly HashSet<string> _warnedFilling = [];

    private CancellationTokenSource? _cancellation;

    private int _generation;

    private DateTime? _lastRecordedOnUtc;

    public StorageAlertService(TrayIconService tray, ILogger<StorageAlertService> logger)
    {
        _tray = tray;
        _logger = logger;
    }

    public void Start()
    {
        if (_cancellation is not null)
        {
            return;
        }

        _cancellation = new CancellationTokenSource();

        CancellationToken token = _cancellation.Token;

        _ = Task.Run(() => RunAsync(token));
    }

    public void Stop()
    {
        CancellationTokenSource? cancellation = _cancellation;
        _cancellation = null;

        if (cancellation is not null)
        {
            try
            {
                cancellation.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }
            finally
            {
                cancellation.Dispose();
            }
        }

        lock (_gate)
        {
            _generation++;

            _warned.Clear();

            _warnedFilling.Clear();

            _lastRecordedOnUtc = null;
        }
    }

    public async Task CheckAsync()
    {
        int generation;

        lock (_gate)
        {
            generation = _generation;
        }

        Result<StorageAlertReport> result = await ScopedHandler.HandleAsync((GetStorageAlerts h) => h.Handle());
        if (result.IsFailure)
        {
            _logger.LogDebug("The storage check could not run: {Reason}", result.Error.Description);

            return;
        }

        IReadOnlyList<StorageAlert> alerts = result.Value.Alerts;
        IReadOnlySet<string> measured = result.Value.MeasuredVolumeIds;

        List<StorageAlert> fresh = [];

        lock (_gate)
        {
            if (generation != _generation)
            {
                return;
            }

            HashSet<string> current = [.. alerts.Select(alert => alert.VolumeId)];

            _warned.RemoveWhere(volumeId => measured.Contains(volumeId) && !current.Contains(volumeId));

            foreach (StorageAlert alert in alerts)
            {
                if (_warned.Add(alert.VolumeId))
                {
                    fresh.Add(alert);
                }
            }
        }

        int count = alerts.Count;

        MainThread.BeginInvokeOnMainThread(() =>
            WeakReferenceMessenger.Default.Send(new StorageAlertsChangedMessage(count)));

        foreach (StorageAlert alert in fresh)
        {
            string names = string.Join(", ", alert.DriveNames);

            _logger.LogWarning(
                "A volume shared by {DriveCount} drive(s) is low on space: {FreePercent}% free.",
                alert.DriveNames.Count,
                alert.FreePercent);

            string message = string.Format(AppResources.TrayStorageLowMessage, names, alert.FreePercent);

            if (!_tray.Notify(AppResources.TrayStorageLow, message))
            {
                Notifier.Warning(message);
            }
        }
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(FirstCheckDelay, cancellationToken);

            await CheckGuardedAsync(cancellationToken);

            using var timer = new PeriodicTimer(CheckInterval);

            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                await CheckGuardedAsync(cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task CheckFillingAsync()
    {
        int generation;

        lock (_gate)
        {
            generation = _generation;
        }

        Result<StorageFillReport> result = await ScopedHandler.HandleAsync((GetFillingVolumes h) => h.Handle());
        if (result.IsFailure)
        {
            _logger.LogDebug("The storage forecast check could not run: {Reason}", result.Error.Description);

            return;
        }

        IReadOnlyList<StorageForecast> filling = result.Value.FillingSoon;
        IReadOnlySet<string> forecast = result.Value.ForecastVolumeIds;

        List<StorageForecast> fresh = [];

        lock (_gate)
        {
            if (generation != _generation)
            {
                return;
            }

            HashSet<string> current = [.. filling.Select(volume => volume.VolumeId)];

            _warnedFilling.RemoveWhere(volumeId => forecast.Contains(volumeId) && !current.Contains(volumeId));

            foreach (StorageForecast volume in filling)
            {
                if (!_warned.Contains(volume.VolumeId) && _warnedFilling.Add(volume.VolumeId))
                {
                    fresh.Add(volume);
                }
            }
        }

        foreach (StorageForecast volume in fresh)
        {
            _logger.LogWarning(
                "A volume shared by {DriveCount} drive(s) is forecast to fill in {Days} day(s).",
                volume.DriveNames.Count,
                volume.DaysUntilFull);

            string message = string.Format(
                AppResources.StorageFillingSoonMessage,
                string.Join(", ", volume.DriveNames),
                StorageText.FullIn(volume.DaysUntilFull ?? 0));

            if (!_tray.Notify(AppResources.StorageFillingSoon, message))
            {
                Notifier.Warning(message);
            }
        }
    }

    private async Task RecordIfDueAsync()
    {
        DateTime utcNow = DateTime.UtcNow;

        lock (_gate)
        {
            if (utcNow - _lastRecordedOnUtc < RecordInterval)
            {
                return;
            }
        }

        Result<int> result = await ScopedHandler.HandleAsync((RecordStorageSamples h) => h.Handle());
        if (result.IsFailure)
        {
            _logger.LogDebug("Storage usage could not be recorded: {Reason}", result.Error.Description);

            return;
        }

        if (result.Value == 0)
        {
            return;
        }

        lock (_gate)
        {
            _lastRecordedOnUtc = utcNow;
        }

        MainThread.BeginInvokeOnMainThread(() =>
            WeakReferenceMessenger.Default.Send(new StorageSamplesRecordedMessage()));
    }

    private async Task CheckGuardedAsync(CancellationToken cancellationToken)
    {
        try
        {
            await CheckAsync();

            await RecordIfDueAsync();

            await CheckFillingAsync();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "A storage check faulted; the next check will run as scheduled.");
        }
    }
}
