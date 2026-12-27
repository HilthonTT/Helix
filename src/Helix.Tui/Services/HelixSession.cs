using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Connector;
using Helix.Application.Abstractions.Desktop;
using Helix.Application.Abstractions.Storage;
using Helix.Application.Abstractions.Time;
using Helix.Application.Core.CommandLine;
using Helix.Application.Features.Auditlogs.Contracts;
using Helix.Application.Features.Auditlogs.Queries;
using Helix.Application.Features.DriveGroups.Commands;
using Helix.Application.Features.DriveGroups.Queries;
using Helix.Application.Features.Drives.Commands;
using Helix.Application.Features.Drives.Contracts;
using Helix.Application.Features.Drives.Queries;
using Helix.Application.Features.Settings.Queries;
using Helix.Application.Features.Users.Commands;
using Helix.Domain.DriveGroups;
using Helix.Domain.Drives;
using Helix.Domain.Users;
using Helix.Infrastructure.CommandLine;
using Helix.Tui.Models;
using Microsoft.Extensions.Logging;
using SettingsModel = Helix.Domain.Settings.Settings;

namespace Helix.Tui.Services;

internal sealed class HelixSession(IServiceProvider services)
{
    private readonly ILoggedInUser _user = services.GetRequiredService<ILoggedInUser>();
    private readonly INasConnector _connector = services.GetRequiredService<INasConnector>();
    private readonly IStorageProbe _storage = services.GetRequiredService<IStorageProbe>();
    private readonly IIdleTimeProvider _idle = services.GetRequiredService<IIdleTimeProvider>();
    private readonly IFileBrowser _files = services.GetRequiredService<IFileBrowser>();
    private readonly ILogger _logger = services.GetRequiredService<ILoggerFactory>().CreateLogger<HelixSession>();

    public string Username => _user.Username;

    public static bool IsHelixRunning => CommandPipe.IsHelixRunning();

    public TimeSpan IdleTime => _idle.GetIdleTime();

    public async Task<Result> SignInAsync(string username, string password)
    {
        Result<User> result = await HandleAsync((LoginUser h) => h.Handle(new LoginUser.Request(username, password)));

        return result.IsSuccess ? Result.Success() : Result.Failure(result.Error);
    }

    public void SignOut() => _user.Logout();

    public Task<Result<SettingsModel>> GetSettingsAsync() => HandleAsync((GetSettings h) => h.Handle());

    public async Task<Result<IReadOnlyList<DriveRow>>> GetDrivesAsync()
    {
        Result<List<Drive>> drives = await HandleAsync((GetDrives h) => h.Handle());
        if (drives.IsFailure)
        {
            return Result.Failure<IReadOnlyList<DriveRow>>(drives.Error);
        }

        DriveRow[] rows = await Task.WhenAll(drives.Value
            .OrderBy(drive => drive.Letter, StringComparer.OrdinalIgnoreCase)
            .Select(drive => Task.Run(() => DriveRow.From(drive, _connector.IsLiveFrom(drive)))));

        return Result.Success<IReadOnlyList<DriveRow>>(rows);
    }

    public Task<IReadOnlyList<VolumeUsage>> MeasureAsync(IReadOnlyCollection<string> letters) =>
        _storage.ProbeAsync(letters);

    public IReadOnlyList<string> InUse(IEnumerable<string> letters) =>
    [
        .. letters
            .Where(letter => _connector.CountOpenHandles(letter) > 0)
            .Order(StringComparer.OrdinalIgnoreCase)
            .Select(letter => $"{letter}:"),
    ];

    public Task<ActionOutcome> ConnectAsync(DriveRow drive) => ChangeAsync(
        new CommandRequest(CommandVerb.Connect, drive.Letter),
        () => HandleAsync((ConnectDrive h) => h.Handle(new ConnectDrive.Request(drive.Id))),
        string.Format(AppResources.LinkConnected, $"{drive.Letter}:"));

    public Task<ActionOutcome> DisconnectAsync(DriveRow drive) => ChangeAsync(
        new CommandRequest(CommandVerb.Disconnect, drive.Letter),
        () => HandleAsync((DisconnectDrive h) => h.Handle(new DisconnectDrive.Request(drive.Id))),
        string.Format(AppResources.LinkDisconnected, $"{drive.Letter}:"));

    public Task<ActionOutcome> ConnectAllAsync() => ChangeAsync(
        new CommandRequest(CommandVerb.ConnectAll),
        () => HandleAsync((ConnectAllDrives h) => h.Handle()),
        AppResources.HotkeyConnectedAll);

    public Task<ActionOutcome> DisconnectAllAsync() => ChangeAsync(
        new CommandRequest(CommandVerb.DisconnectAll),
        () => HandleAsync((DisconnectAllDrives h) => h.Handle()),
        AppResources.HotkeyDisconnectedAll);

    public Task<ActionOutcome> ChangeGroupAsync(DriveGroup group, bool disconnect) => ChangeAsync(
        new CommandRequest(disconnect ? CommandVerb.DisconnectGroup : CommandVerb.ConnectGroup, group.Name),
        () => HandleAsync((ConnectDriveGroup h) => h.Handle(new ConnectDriveGroup.Request(group.Id, disconnect))),
        string.Format(disconnect ? AppResources.LinkDisconnected : AppResources.LinkConnected, group.Name));

    public async Task<ActionOutcome> DeleteAsync(DriveRow drive)
    {
        if (IsHelixRunning && drive.Connected)
        {
            ActionOutcome disconnected = await DisconnectAsync(drive);
            if (!disconnected.Succeeded)
            {
                return disconnected;
            }
        }

        Result result = await HandleAsync((DeleteDrive h) => h.Handle(new DeleteDrive.Request(drive.Id)));

        return Outcome(result, string.Format(AppResources.AuditDriveDeleted, drive.Label));
    }

    public async Task<ActionOutcome> WakeAsync(DriveRow drive)
    {
        Result result = await HandleAsync((WakeDrive h) => h.Handle(new WakeDrive.Request(drive.Id)));

        return Outcome(result, string.Format(AppResources.WakeSent, drive.Name));
    }

    public ActionOutcome Open(DriveRow drive)
    {
        string path = _connector.GetMountPath(drive.Letter);

        return Outcome(_files.Open(path), path);
    }

    public async Task<ActionOutcome> CreateAsync(DriveForm form)
    {
        Result<Drive> result = await HandleAsync((CreateDrive h) => h.Handle(new CreateDrive.Request(
            form.Letter,
            form.Host,
            form.Name,
            form.Username,
            form.Password,
            form.AutoConnect,
            Protocol: form.Protocol)));

        return result.IsSuccess
            ? new ActionOutcome(true, AppResources.DriveAddedOne)
            : new ActionOutcome(false, ErrorText.For(result.Error));
    }

    public async Task<ActionOutcome> TestAsync(DriveForm form)
    {
        Result result = await HandleAsync((TestDriveConnection h) => h.Handle(new TestDriveConnection.Request(
            form.Letter,
            form.Host,
            form.Name,
            form.Username,
            form.Password,
            Protocol: form.Protocol)));

        return Outcome(result, AppResources.ConnectionTestSucceeded);
    }

    public Task<Result<List<string>>> GetFreeLettersAsync() => HandleAsync((GetAvailableDriveLetters h) => h.Handle());

    public Task<Result<List<DriveGroup>>> GetGroupsAsync() => HandleAsync((GetDriveGroups h) => h.Handle());

    public Task<Result<AuditlogPage>> GetHistoryAsync(int take) =>
        HandleAsync((GetAuditlogs h) => h.Handle(new GetAuditlogs.Request(Take: take)));

    public Task<Result<DriveDiagnosis>> DiagnoseAsync(DriveRow drive) =>
        HandleAsync((DiagnoseDrive h) => h.Handle(new DiagnoseDrive.Request(drive.Id)));

    public void Log(Exception exception) =>
        _logger.LogError(exception, "An action in the terminal interface failed.");

    private async Task<ActionOutcome> ChangeAsync(CommandRequest request, Func<Task<Result>> handle, string success)
    {
        if (!IsHelixRunning)
        {
            return Outcome(await handle(), success);
        }

        string? reply = CommandPipe.Send(request with { UserId = _user.UserId });

        if (string.IsNullOrEmpty(reply))
        {
            return new ActionOutcome(false, AppResources.TuiNoAnswer);
        }

        return reply.StartsWith(CommandPipe.Success, StringComparison.Ordinal)
            ? new ActionOutcome(true, success)
            : new ActionOutcome(false, reply[1..].Replace(CommandRequest.LineBreak, '\n'));
    }

    private static ActionOutcome Outcome(Result result, string success) =>
        result.IsSuccess ? new ActionOutcome(true, success) : new ActionOutcome(false, ErrorText.For(result.Error));

    private async Task<TResult> HandleAsync<THandler, TResult>(Func<THandler, Task<TResult>> handle)
        where THandler : notnull
    {
        using IServiceScope scope = services.CreateScope();

        return await handle(scope.ServiceProvider.GetRequiredService<THandler>());
    }
}
