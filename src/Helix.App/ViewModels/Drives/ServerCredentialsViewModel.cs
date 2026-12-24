using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Helix.App.Messaging.Drives;
using Helix.App.Models;
using Helix.App.Resources.Languages;
using Helix.App.Services;
using Helix.Application.Core.Drives;
using Helix.Application.Features.Drives.Commands;
using Helix.Application.Features.Drives.Contracts;
using Helix.Application.Features.Drives.Queries;
using Helix.Domain.Drives;
using Helix.Domain.Users;
using Microsoft.Extensions.Logging;
using System.Globalization;

namespace Helix.App.ViewModels.Drives;

internal sealed partial class ServerCredentialsViewModel : BaseViewModel
{
    private static readonly HashSet<string> RefusalsBeforeTheServer =
    [
        "Validation.MissingFields",
        AuthenticationErrors.InvalidPermissions.Code,
        "Drive.NotFound",
        DriveErrors.NoCredentials.Code,
    ];

    private Guid _driveId;
    private int _load;

    public ServerCredentialsViewModel()
    {
        Subtitle = string.Empty;
        AppliesTo = string.Empty;
        Username = string.Empty;
        Password = string.Empty;
        Problem = string.Empty;

        RegisterMessages();
    }

    [ObservableProperty]
    public partial string Subtitle { get; set; }

    [ObservableProperty]
    public partial string AppliesTo { get; set; }

    [ObservableProperty]
    public partial string Username { get; set; }

    [ObservableProperty]
    public partial string Password { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProblem))]
    public partial string Problem { get; set; }

    public bool HasProblem => Problem.Length > 0;

    [ObservableProperty]
    public partial bool CanSaveUnchecked { get; set; }

    [RelayCommand]
    private Task SaveAsync() => ChangeAsync(skipCheck: false);

    [RelayCommand]
    private Task SaveUncheckedAsync() => ChangeAsync(skipCheck: true);

    [RelayCommand]
    private static void Close()
    {
        WeakReferenceMessenger.Default.Send(new ServerCredentialsMessage(false, null));
    }

    partial void OnUsernameChanged(string value) => ClearProblem();

    partial void OnPasswordChanged(string value) => ClearProblem();

    private void ClearProblem()
    {
        Problem = string.Empty;
        CanSaveUnchecked = false;
    }

    private async Task ChangeAsync(bool skipCheck)
    {
        if (IsBusy || _driveId == Guid.Empty)
        {
            return;
        }

        int load = _load;

        try
        {
            IsBusy = true;

            var request = new ChangeServerCredentials.Request(_driveId, Username, Password, skipCheck);

            Result<ServerCredentialChange> result = await Task.Run(() =>
                ScopedHandler.HandleAsync((ChangeServerCredentials h) => h.Handle(request)));

            if (result.IsFailure)
            {
                if (load != _load || RefusalsBeforeTheServer.Contains(result.Error.Code))
                {
                    await DisplayErrorAsync(result.Error);

                    return;
                }

                AppLog.For<ServerCredentialsViewModel>().LogInformation(
                    "The new server credentials were not accepted: {Reason}", result.Error.Code);

                Problem = ErrorText.For(result.Error);
                CanSaveUnchecked = ServerAccounts.IsOutOfReach(result.Error);

                return;
            }

            ServerCredentialChange change = result.Value;
            string letters = Letters(change.Letters);

            if (load == _load)
            {
                Password = string.Empty;

                Close();
            }

            if (change.Checked)
            {
                Notifier.Success(string.Format(CultureInfo.CurrentCulture, AppResources.ServerCredentialsChanged, letters));
            }
            else
            {
                Notifier.Warning(string.Format(CultureInfo.CurrentCulture, AppResources.ServerCredentialsChangedUnchecked, letters));
            }
        }
        catch (Exception ex)
        {
            AppLog.For<ServerCredentialsViewModel>().LogError(ex, "Changing the server credentials failed.");

            Notifier.Error(AppResources.UnexpectedError);
        }
        finally
        {
            if (load == _load)
            {
                IsBusy = false;
            }
        }
    }

    private async Task OpenAsync(DriveDisplay drive)
    {
        int load = ++_load;

        IsBusy = false;
        _driveId = drive.Id;
        Subtitle = string.Format(CultureInfo.CurrentCulture, AppResources.ServerCredentialsSubtitle, drive.Host);
        Username = string.Empty;
        Password = string.Empty;
        AppliesTo = string.Empty;
        ClearProblem();

        Result<List<Drive>> drives = await Task.Run(() => ScopedHandler.HandleAsync((GetDrives h) => h.Handle()));
        if (load != _load)
        {
            return;
        }

        if (drives.IsFailure)
        {
            await DisplayErrorAsync(drives.Error);

            Close();

            return;
        }

        if (drives.Value.FirstOrDefault(candidate => candidate.Id == drive.Id) is not Drive current)
        {
            Close();

            return;
        }

        Username = current.Username;

        IEnumerable<string> letters = ServerAccounts.SharingAccountWith(current, drives.Value)
            .Select(sibling => sibling.Letter)
            .Order(StringComparer.OrdinalIgnoreCase);

        AppliesTo = string.Format(CultureInfo.CurrentCulture, AppResources.ServerCredentialsAppliesTo, Letters(letters));
        ClearProblem();
    }

    private static string Letters(IEnumerable<string> letters) =>
        string.Join(", ", letters.Select(letter => $"{letter}:"));

    private void RegisterMessages()
    {
        WeakReferenceMessenger.Default.Register<ServerCredentialsMessage>(this, async (r, m) =>
        {
            if (!m.Value || m.Drive is null)
            {
                return;
            }

            try
            {
                await OpenAsync(m.Drive);
            }
            catch (Exception ex)
            {
                AppLog.For<ServerCredentialsViewModel>().LogError(ex, "Opening the server credentials sheet failed.");

                Close();
            }
        });
    }
}
