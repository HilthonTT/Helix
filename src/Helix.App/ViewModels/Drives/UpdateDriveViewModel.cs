using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Helix.App.Messaging.Drives;
using Helix.App.Models;
using Helix.App.Resources.Languages;
using Helix.App.Services;
using Helix.App.ViewModels;
using Helix.Application.Abstractions.Connector;
using Helix.Application.Features.Drives.Commands;
using Helix.Application.Features.Drives.Contracts;
using Helix.Application.Features.Drives.Queries;
using Helix.Domain.Drives;
using Microsoft.Extensions.Logging;
using System.Collections.ObjectModel;
using System.ComponentModel;

namespace Helix.App.ViewModels.Drives;

internal sealed partial class UpdateDriveViewModel : BaseViewModel
{
    public UpdateDriveViewModel()
    {
        Drive = new();
        HideSecrets = true;
        AvailableLetters = [];
        NetworkPin = new();

        RegisterMessages();
    }

    private List<Drive> _otherDrives = [];
    private int _load;
    private string _originalUsername = string.Empty;
    private string _originalPassword = string.Empty;

    [ObservableProperty]
    public partial UpdateDriveModel Drive { get; set; }

    partial void OnDriveChanged(UpdateDriveModel oldValue, UpdateDriveModel newValue)
    {
        if (oldValue is not null)
        {
            oldValue.PropertyChanged -= OnDrivePropertyChanged;
        }

        newValue.PropertyChanged += OnDrivePropertyChanged;

        RefreshCredentialScope();
    }

    private void OnDrivePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(UpdateDriveModel.Host) or
            nameof(UpdateDriveModel.ProtocolIndex) or
            nameof(UpdateDriveModel.Username) or
            nameof(UpdateDriveModel.Password))
        {
            RefreshCredentialScope();
        }
    }

    public NetworkPinModel NetworkPin { get; }

    [ObservableProperty]
    public partial bool ApplyCredentialsToServer { get; set; }

    public int SameServerCount => _otherDrives.Count(d => d.Protocol.UsesCredentials() && d.IsOnSameServerAs(Drive.Host ?? string.Empty));

    public bool ShowApplyCredentials =>
        Drive.UsesCredentials &&
        SameServerCount > 0 &&
        (!string.Equals(Drive.Username, _originalUsername, StringComparison.Ordinal) ||
         !string.Equals(Drive.Password, _originalPassword, StringComparison.Ordinal));

    public string ApplyCredentialsLabel => SameServerCount == 1
        ? AppResources.ApplyCredentialsToServerOne
        : string.Format(AppResources.ApplyCredentialsToServerMany, SameServerCount);

    private void RefreshCredentialScope()
    {
        OnPropertyChanged(nameof(SameServerCount));
        OnPropertyChanged(nameof(ShowApplyCredentials));
        OnPropertyChanged(nameof(ApplyCredentialsLabel));
    }

    [ObservableProperty]
    public partial ObservableCollection<string> AvailableLetters { get; set; }

    [ObservableProperty]
    public partial bool HideSecrets { get; set; }

    public IReadOnlyList<string> ProtocolNames => DriveProtocolText.Names;

    public bool SupportsPersistentMappings => DrivePlatform.SupportsPersistentMappings;

    public bool SupportsHostnameConnect => DrivePlatform.SupportsHostnameConnect;

    public bool SupportsMacLookUp => App.ServiceProvider.GetRequiredService<IWakeOnLan>().CanLookUp;

    [RelayCommand]
    private async Task UpdateAsync()
    {
        if (IsBusy)
        {
            return;
        }

        int load = _load;

        try
        {
            IsBusy = true;

            UpdateDriveModel edited = Drive;

            var request = new UpdateDrive.Request(
                edited.Id,
                edited.Letter,
                edited.Host,
                edited.Name,
                edited.Username,
                edited.Password,
                edited.AutoConnect,
                edited.Persistent,
                edited.ConnectByHostname,
                NetworkPin.NetworkId,
                NetworkPin.NetworkName,
                edited.MacAddress,
                ApplyCredentialsToServer && ShowApplyCredentials,
                edited.RemoteHost,
                edited.Protocol,
                edited.PortNumber);

            Result<DriveUpdate> result = await Task.Run(() => ScopedHandler.HandleAsync((UpdateDrive h) => h.Handle(request)));
            if (result.IsFailure)
            {
                await DisplayErrorAsync(result.Error);
                return;
            }

            var driveDisplay = new DriveDisplay(edited);

            if (load == _load)
            {
                Close();
            }

            if (request.ApplyCredentialsToServer)
            {
                Notifier.Success(AppResources.CredentialsAppliedToServer);
            }

            WeakReferenceMessenger.Default.Send(new DriveUpdatedMessage(driveDisplay));

            if (result.Value.RemountError is Error remountError)
            {
                Notifier.Error(ErrorText.Line(request.Letter, remountError));

                WeakReferenceMessenger.Default.Send(new CheckDrivesStatusMessage());
            }
        }
        finally
        {
            if (load == _load)
            {
                IsBusy = false;
            }
        }
    }

    [RelayCommand]
    private async Task TestConnectionAsync()
    {
        if (IsBusy)
        {
            return;
        }

        int load = _load;

        try
        {
            IsBusy = true;

            var request = new TestDriveConnection.Request(
                Drive.Letter,
                Drive.Host,
                Drive.Name,
                Drive.Username,
                Drive.Password,
                Drive.ConnectByHostname,
                Drive.RemoteHost,
                Drive.Protocol,
                Drive.PortNumber,
                NetworkPin.NetworkId);

            Result result = await ScopedHandler.HandleAsync((TestDriveConnection h) => h.Handle(request));
            if (result.IsFailure)
            {
                await DisplayErrorAsync(result.Error);
                return;
            }

            await DisplaySuccessAsync(AppResources.ConnectionTestSucceeded);
        }
        finally
        {
            if (load == _load)
            {
                IsBusy = false;
            }
        }
    }

    [RelayCommand]
    private async Task LookUpMacAddressAsync()
    {
        if (IsBusy)
        {
            return;
        }

        int load = _load;

        try
        {
            IsBusy = true;

            UpdateDriveModel form = Drive;
            var request = new LookUpMacAddress.Request(form.Host);

            Result<string> result = await ScopedHandler.HandleAsync((LookUpMacAddress h) => h.Handle(request));
            if (result.IsFailure)
            {
                await DisplayErrorAsync(result.Error);
                return;
            }

            form.MacAddress = result.Value;
        }
        finally
        {
            if (load == _load)
            {
                IsBusy = false;
            }
        }
    }

    [RelayCommand]
    private static void Close()
    {
        WeakReferenceMessenger.Default.Send(new UpdateDriveMessage(false, Guid.Empty));
    }

    private async Task LoadAvailableLettersAsync(Guid driveId, int load)
    {
        var request = new GetAvailableDriveLetters.Request(driveId);

        Result<List<string>> result = await Task.Run(() => ScopedHandler.HandleAsync(
            (GetAvailableDriveLetters h) => h.Handle(request)));
        if (result.IsFailure || load != _load)
        {
            return;
        }

        AvailableLetters = new(result.Value);
    }

    private void RegisterMessages()
    {
        WeakReferenceMessenger.Default.Register<UpdateDriveMessage>(this, async (r, m) =>
        {
            if (m.DriveId == Guid.Empty)
            {
                return;
            }

            int load = ++_load;

            IsBusy = true;
            HideSecrets = true;
            ApplyCredentialsToServer = false;
            _otherDrives = [];
            _originalUsername = string.Empty;
            _originalPassword = string.Empty;
            Drive = new UpdateDriveModel();

            try
            {
                var request = new GetDriveById.Request(m.DriveId);

                Result<Drive> result = await Task.Run(() => ScopedHandler.HandleAsync((GetDriveById h) => h.Handle(request)));
                if (load != _load)
                {
                    return;
                }

                if (result.IsFailure)
                {
                    Close();
                    return;
                }

                _originalUsername = result.Value.Username;
                _originalPassword = result.Value.Password;

                Result<List<Drive>> drives = await Task.Run(() => ScopedHandler.HandleAsync((GetDrives h) => h.Handle()));
                if (load != _load)
                {
                    return;
                }

                _otherDrives = drives.IsSuccess ? [.. drives.Value.Where(d => d.Id != m.DriveId)] : [];

                await LoadAvailableLettersAsync(m.DriveId, load);
                if (load != _load)
                {
                    return;
                }

                Drive = new UpdateDriveModel(result.Value);

                NetworkPin.BeginLoad(result.Value.HomeNetworkId, result.Value.HomeNetworkName);
            }
            catch (Exception ex)
            {
                AppLog.For<UpdateDriveViewModel>().LogError(ex, "Could not open the drive for editing.");

                if (load == _load)
                {
                    Close();
                }
            }
            finally
            {
                if (load == _load)
                {
                    IsBusy = false;
                }
            }
        });
    }
}
