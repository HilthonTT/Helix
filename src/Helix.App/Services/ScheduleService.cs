using CommunityToolkit.Mvvm.Messaging;
using Helix.App.Messaging.Drives;
using Helix.App.Messaging.Notifications;
using Helix.App.Messaging.Schedules;
using Helix.App.Resources.Languages;
using Helix.Application.Abstractions.Connector;
using Helix.Application.Features.Schedules.Commands;
using Helix.Application.Features.Schedules.Contracts;
using Helix.Application.Features.SyncJobs.Commands;
using Helix.Application.Features.SyncJobs.Contracts;
using System.Globalization;
using Microsoft.Extensions.Logging;

namespace Helix.App.Services;

internal sealed class ScheduleService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(20);

    private readonly IDriveMonitor _monitor;
    private readonly TrayIconService _tray;
    private readonly ILogger<ScheduleService> _logger;

    private CancellationTokenSource? _cancellation;

    public ScheduleService(IDriveMonitor monitor, TrayIconService tray, ILogger<ScheduleService> logger)
    {
        _monitor = monitor;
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

        if (cancellation is null)
        {
            return;
        }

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

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var timer = new PeriodicTimer(CheckInterval);

            do
            {
                await CheckGuardedAsync(cancellationToken);
            }
            while (await timer.WaitForNextTickAsync(cancellationToken));
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task CheckGuardedAsync(CancellationToken cancellationToken)
    {
        try
        {
            await CheckAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "A schedule check faulted; the next check will run as usual.");
        }
    }

    public async Task RunNowAsync(Guid scheduleId)
    {
        Result<ScheduleRun> result = await Task.Run(() => ScopedHandler.HandleAsync(
            (RunSchedule h) => h.Handle(new RunSchedule.Request(scheduleId))));

        if (result.IsFailure)
        {
            Notifier.Error(result.Error);

            return;
        }

        ScheduleRun run = result.Value;

        if (run.StartsSyncJob)
        {
            await Task.Run(() => RunSyncJobAsync(run, byHand: true, CancellationToken.None));

            return;
        }

        await Task.Run(() => AfterRunsAsync([result.Value], CancellationToken.None));

        string title = ScheduleText.Title(run.Action, run.GroupName);

        if (run.Outcome.IsSuccess)
        {
            _logger.LogInformation("A schedule was run by hand: {Action} on {Count} drive(s).", run.Action, run.DriveIds.Count);

            Notifier.Success(string.Format(AppResources.ScheduleRanNow, title));

            return;
        }

        _logger.LogWarning("A schedule run by hand did not fully succeed: {Action} — {Reason}", run.Action, run.Outcome.Error.Code);

        Notifier.Error(
            $"{string.Format(AppResources.ScheduleRunNowFailed, title)}{Environment.NewLine}{ErrorText.For(run.Outcome.Error)}");
    }

    private async Task CheckAsync(CancellationToken cancellationToken)
    {
        Result<List<ScheduleRun>> result = await ScopedHandler.HandleAsync(
            (RunDueSchedules h) => h.Handle(cancellationToken));

        if (result.IsFailure)
        {
            _logger.LogDebug("The schedule check could not run: {Reason}", result.Error.Description);

            return;
        }

        if (result.Value.Count == 0)
        {
            return;
        }

        MainThread.BeginInvokeOnMainThread(() =>
            WeakReferenceMessenger.Default.Send(new SchedulesRanMessage()));

        List<ScheduleRun> driveRuns = [.. result.Value.Where(run => !run.StartsSyncJob)];

        foreach (ScheduleRun run in result.Value.Where(run => run.StartsSyncJob))
        {
            _ = Task.Run(() => RunSyncJobAsync(run, byHand: false, cancellationToken), CancellationToken.None);
        }

        if (driveRuns.Count == 0)
        {
            return;
        }

        await AfterRunsAsync(driveRuns, cancellationToken);

        foreach (ScheduleRun run in driveRuns)
        {
            Report(run);
        }
    }

    private async Task RunSyncJobAsync(ScheduleRun run, bool byHand, CancellationToken cancellationToken)
    {
        string title = ScheduleText.Title(run.Action, run.SyncJobName);

        try
        {
            var request = new RunSyncJob.Request(run.SyncJobId!.Value, Unattended: true);

            Result<SyncJobRun> result = await ScopedHandler.HandleAsync(
                (RunSyncJob h) => h.Handle(request, null, cancellationToken));

            if (result.IsFailure)
            {
                _logger.LogWarning("A scheduled sync job did not run: {Reason}", result.Error.Code);

                string failure = string.Format(
                    byHand ? AppResources.ScheduleRunNowFailed : AppResources.ScheduleRunFailed,
                    title);

                Tell($"{failure}{Environment.NewLine}{ErrorText.For(result.Error)}", failed: true, byHand);

                return;
            }

            SyncJobRun outcome = result.Value;

            _logger.LogInformation(
                "A scheduled sync job ran: {Copied} copied, {Failed} failed, {Left} deletion(s) left for a manual run.",
                outcome.Copied,
                outcome.Failed,
                outcome.DeletionsLeft);

            Tell(
                SyncSummary(run.SyncJobName ?? string.Empty, outcome),
                IsClean(outcome) ? NotificationKind.Success : NotificationKind.Warning,
                byHand);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "A scheduled sync job faulted.");

            Tell(string.Format(AppResources.ScheduleRunFailed, title), failed: true, byHand);
        }
        finally
        {
            MainThread.BeginInvokeOnMainThread(() =>
                WeakReferenceMessenger.Default.Send(new SchedulesRanMessage()));
        }
    }

    private static bool IsClean(SyncJobRun run) =>
        !run.Cancelled && run.Failed == 0 && !run.DeletionsHeld && run.DeletionsLeft == 0;

    private static string SyncSummary(string name, SyncJobRun run)
    {
        string summary = string.Format(
            CultureInfo.CurrentCulture,
            AppResources.SyncRanSummary,
            name,
            run.Copied,
            ByteText.Format(run.CopiedBytes),
            run.Deleted);

        if (run.Cancelled)
        {
            summary = string.Format(CultureInfo.CurrentCulture, AppResources.SyncCancelled, summary);
        }
        else if (run.Failed > 0)
        {
            summary = string.Format(CultureInfo.CurrentCulture, AppResources.SyncRanWithFailures, summary, run.Failed);
        }

        List<string> lines = [summary];

        if (run.DeletionsHeld)
        {
            lines.Add(AppResources.SyncDeletionsHeld);
        }

        if (run.DeletionsLeft > 0)
        {
            lines.Add(string.Format(CultureInfo.CurrentCulture, AppResources.ScheduleSyncDeletionsLeft, run.DeletionsLeft));
        }

        return string.Join(Environment.NewLine, lines);
    }

    private async Task AfterRunsAsync(List<ScheduleRun> runs, CancellationToken cancellationToken)
    {
        await _monitor.PollAsync(cancellationToken);

        List<Guid> touched = [.. runs.SelectMany(run => run.DriveIds).Distinct()];

        MainThread.BeginInvokeOnMainThread(() =>
        {
            WeakReferenceMessenger.Default.Send(new CheckDrivesStatusMessage());

            foreach (Guid driveId in touched)
            {
                WeakReferenceMessenger.Default.Send(new NotifyDriveConnectivityMessage(driveId));
            }
        });

        await _tray.RefreshAsync();
    }

    private void Report(ScheduleRun run)
    {
        if (run.Outcome.IsSuccess)
        {
            _logger.LogInformation(
                "A schedule ran: {Action} on {Count} drive(s).",
                run.Action,
                run.DriveIds.Count);

            Tell(ScheduleText.Ran(run.Action, run.GroupName), failed: false);

            return;
        }

        _logger.LogWarning(
            "A schedule did not fully succeed: {Action} — {Reason}",
            run.Action,
            run.Outcome.Error.Code);

        string title = string.Format(AppResources.ScheduleRunFailed, ScheduleText.Title(run.Action, run.GroupName));

        Tell($"{title}{Environment.NewLine}{ErrorText.For(run.Outcome.Error)}", failed: true);
    }

    private void Tell(string message, bool failed, bool byHand = false) =>
        Tell(message, failed ? NotificationKind.Error : NotificationKind.Success, byHand);

    private void Tell(string message, NotificationKind kind, bool byHand)
    {
        if (!byHand && _tray.Notify(AppResources.ScheduleNotification, message))
        {
            return;
        }

        Notifier.Send(kind, message);
    }
}
