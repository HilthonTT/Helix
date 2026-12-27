using CommunityToolkit.Mvvm.Messaging;
using Helix.App.Messaging.Drives;
using Helix.App.Messaging.NasSystems;
using Helix.App.Resources.Languages;
using Helix.Application.Core.NasSystems;
using Helix.Application.Features.NasSystems.Commands;
using Helix.Application.Features.NasSystems.Contracts;
using Helix.Application.Features.NasSystems.Queries;
using Microsoft.Extensions.Logging;
using System.Globalization;

namespace Helix.App.Services;

internal sealed class NasHealthService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(2);

    private static readonly TimeSpan FirstCheckDelay = TimeSpan.FromSeconds(5);

    private static readonly TimeSpan FreshFor = TimeSpan.FromSeconds(30);

    private readonly TrayIconService _tray;
    private readonly ILogger<NasHealthService> _logger;
    private readonly Lock _gate = new();
    private readonly SemaphoreSlim _checking = new(1, 1);
    private readonly SemaphoreSlim _detecting = new(1, 1);

    private readonly Dictionary<string, NasIssueSeverity> _warned = [];

    private CancellationTokenSource? _cancellation;
    private int _generation;
    private volatile bool _checkAgain;
    private DateTime _lastCheckedOnUtc = DateTime.MinValue;

    public NasHealthService(TrayIconService tray, ILogger<NasHealthService> logger)
    {
        _tray = tray;
        _logger = logger;

        WeakReferenceMessenger.Default.Register<NasHealthService, NasSystemsChangedMessage>(this, static (recipient, message) =>
            recipient.CheckSoon());
        WeakReferenceMessenger.Default.Register<NasHealthService, DrivesCreatedMessage>(this, static (recipient, message) =>
            recipient.CheckSoon());
        WeakReferenceMessenger.Default.Register<NasHealthService, DriveUpdatedMessage>(this, static (recipient, message) =>
            recipient.CheckSoon());
        WeakReferenceMessenger.Default.Register<NasHealthService, DriveDeletedMessage>(this, static (recipient, message) =>
            recipient.CheckSoon());
    }

    public IReadOnlyList<NasSystemHealth>? Latest { get; private set; }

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
            _lastCheckedOnUtc = DateTime.MinValue;
            Latest = null;
        }
    }

    public Task RefreshIfStaleAsync()
    {
        bool stale;

        lock (_gate)
        {
            stale = DateTime.UtcNow - _lastCheckedOnUtc > FreshFor;
        }

        return stale && _cancellation is not null ? Task.Run(CheckGuardedAsync) : Task.CompletedTask;
    }

    public async Task<Result<NasDetectionReport>> DetectAsync(bool force)
    {
        await _detecting.WaitAsync();

        try
        {
            var request = new DetectNasSystems.Request(force);

            return await ScopedHandler.HandleAsync((DetectNasSystems h) => h.Handle(request));
        }
        finally
        {
            _detecting.Release();
        }
    }

    private void CheckSoon()
    {
        if (_cancellation is not null)
        {
            _checkAgain = true;

            _ = Task.Run(CheckGuardedAsync);
        }
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(FirstCheckDelay, cancellationToken);

            _checkAgain = true;

            await CheckGuardedAsync();

            using var timer = new PeriodicTimer(CheckInterval);

            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                await CheckGuardedAsync();
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task CheckGuardedAsync()
    {
        do
        {
            if (!await _checking.WaitAsync(0))
            {
                return;
            }

            try
            {
                _checkAgain = false;

                await CheckAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "The NAS health check failed.");
            }
            finally
            {
                _checking.Release();
            }
        }
        while (_checkAgain && _cancellation is not null);
    }

    private async Task CheckAsync()
    {
        int generation;

        lock (_gate)
        {
            generation = _generation;
        }

        Result<NasDetectionReport> detection = await DetectAsync(force: false);
        if (detection.IsFailure)
        {
            _logger.LogDebug("Looking for a NAS behind the drives could not run: {Reason}", detection.Error.Description);
        }

        Result<List<NasSystemHealth>> result = await ScopedHandler.HandleAsync((GetNasHealth h) => h.Handle());
        if (result.IsFailure)
        {
            _logger.LogDebug("The NAS health check could not run: {Reason}", result.Error.Description);

            return;
        }

        List<(NasSystemHealth System, NasIssue Issue)> fresh = [];

        lock (_gate)
        {
            if (generation != _generation)
            {
                return;
            }

            _lastCheckedOnUtc = DateTime.UtcNow;
            Latest = result.Value;

            foreach (NasSystemHealth system in result.Value.Where(system => system.IsReachable))
            {
                string prefix = $"{system.NasSystemId}:";
                HashSet<string> current = [.. system.Issues.Select(issue => prefix + issue.Key)];

                Forget(key => key.StartsWith(prefix, StringComparison.Ordinal) && !current.Contains(key));

                foreach (NasIssue issue in system.Issues)
                {
                    string key = prefix + issue.Key;

                    if (_warned.TryGetValue(key, out NasIssueSeverity announced) && issue.Severity <= announced)
                    {
                        continue;
                    }

                    _warned[key] = issue.Severity;
                    fresh.Add((system, issue));
                }
            }

            HashSet<string> known = [.. result.Value.Select(system => $"{system.NasSystemId}:")];
            Forget(key => !known.Any(prefix => key.StartsWith(prefix, StringComparison.Ordinal)));
        }

        IReadOnlyList<NasSystemHealth> snapshot = result.Value;

        MainThread.BeginInvokeOnMainThread(() =>
            WeakReferenceMessenger.Default.Send(new NasHealthChangedMessage(snapshot)));

        foreach ((NasSystemHealth system, NasIssue issue) in fresh)
        {
            _logger.LogWarning("A NAS reported {Kind} ({Severity}).", issue.Kind, issue.Severity);

            string message = string.Format(CultureInfo.CurrentCulture, AppResources.NasAlertLine, system.Name, NasText.Issue(issue));

            if (!_tray.Notify(AppResources.TrayNasIssue, message))
            {
                if (issue.Severity == NasIssueSeverity.Critical)
                {
                    Notifier.Error(message);
                }
                else
                {
                    Notifier.Warning(message);
                }
            }
        }
    }

    private void Forget(Func<string, bool> stale)
    {
        foreach (string key in _warned.Keys.Where(stale).ToList())
        {
            _warned.Remove(key);
        }
    }
}
