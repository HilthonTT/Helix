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

internal sealed partial class CreateDriveViewModel : BaseViewModel
{
    public CreateDriveViewModel()
    {
        Form = new();
        HideSecrets = true;
        AvailableLetters = [];
        Shares = [];
        Servers = [];
        NetworkPin = new();

        RegisterMessages();
    }

    private int _load;

    [ObservableProperty]
    public partial CreateDriveModel Form { get; set; }

    partial void OnFormChanged(CreateDriveModel oldValue, CreateDriveModel newValue)
    {
        if (oldValue is not null)
        {
            oldValue.PropertyChanged -= OnFormPropertyChanged;
        }

        newValue.PropertyChanged += OnFormPropertyChanged;

        ClearShares();
        ClearServers();
    }

    private void OnFormPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(CreateDriveModel.Host) or nameof(CreateDriveModel.ProtocolIndex))
        {
            ClearShares();
        }
    }

    [ObservableProperty]
    public partial ObservableCollection<string> AvailableLetters { get; set; }

    [ObservableProperty]
    public partial bool HideSecrets { get; set; }

    public NetworkPinModel NetworkPin { get; }

    public IReadOnlyList<string> ProtocolNames => DriveProtocolText.Names;

    public bool SupportsPersistentMappings => DrivePlatform.SupportsPersistentMappings;

    public bool SupportsHostnameConnect => DrivePlatform.SupportsHostnameConnect;

    public bool SupportsShareBrowsing => DrivePlatform.SupportsShareBrowsing;

    public bool SupportsMacLookUp => App.ServiceProvider.GetRequiredService<IWakeOnLan>().CanLookUp;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasShares))]
    [NotifyPropertyChangedFor(nameof(ShowNoShares))]
    public partial ObservableCollection<ShareOption> Shares { get; set; }

    partial void OnSharesChanged(ObservableCollection<ShareOption> oldValue, ObservableCollection<ShareOption> newValue)
    {
        foreach (ShareOption share in oldValue ?? [])
        {
            share.PropertyChanged -= OnShareChanged;
        }

        foreach (ShareOption share in newValue)
        {
            share.PropertyChanged += OnShareChanged;
        }

        RefreshShareSelection();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowNoShares))]
    public partial bool SharesListed { get; set; }

    public bool HasShares => Shares.Count > 0;

    public bool ShowNoShares => SharesListed && !HasShares;

    public int SelectedShareCount => Shares.Count(share => share.IsSelected);

    public bool IsMultiShare => SelectedShareCount > 1;

    public bool IsSingleShare => !IsMultiShare;

    public string SharesSelectedText => string.Format(AppResources.SharesSelected, SelectedShareCount);

    private void OnShareChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ShareOption.IsSelected))
        {
            return;
        }

        ShareOption[] selected = [.. Shares.Where(share => share.IsSelected)];
        if (selected.Length == 1)
        {
            Form.Name = selected[0].Name;
        }

        RefreshShareSelection();
    }

    private void RefreshShareSelection()
    {
        OnPropertyChanged(nameof(SelectedShareCount));
        OnPropertyChanged(nameof(IsMultiShare));
        OnPropertyChanged(nameof(IsSingleShare));
        OnPropertyChanged(nameof(SharesSelectedText));
    }

    private void ClearShares()
    {
        Shares = [];
        SharesListed = false;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasServers))]
    [NotifyPropertyChangedFor(nameof(ShowNoServers))]
    public partial ObservableCollection<ServerOption> Servers { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowNoServers))]
    public partial bool ServersListed { get; set; }

    [ObservableProperty]
    public partial bool IsDiscovering { get; set; }

    public bool HasServers => Servers.Count > 0;

    public bool ShowNoServers => ServersListed && !HasServers;

    private void ClearServers()
    {
        Servers = [];
        ServersListed = false;
    }

    [RelayCommand]
    private async Task FindServersAsync()
    {
        if (IsBusy)
        {
            return;
        }

        int load = _load;

        try
        {
            IsBusy = true;
            IsDiscovering = true;
            ClearServers();

            CreateDriveModel form = Form;

            Result<List<DiscoveredServer>> result = await Task.Run(
                () => ScopedHandler.HandleAsync((DiscoverServers h) => h.Handle()));
            if (result.IsFailure)
            {
                await DisplayErrorAsync(result.Error);
                return;
            }

            if (!ReferenceEquals(form, Form))
            {
                return;
            }

            Servers = [.. result.Value.Select(server => new ServerOption(server))];
            ServersListed = true;
        }
        finally
        {
            IsDiscovering = false;

            if (load == _load)
            {
                IsBusy = false;
            }
        }
    }

    [RelayCommand]
    private void PickServer(ServerOption server)
    {
        Form.Host = server.Address;
        ClearServers();
    }

    [RelayCommand]
    private async Task BrowseSharesAsync()
    {
        if (IsBusy)
        {
            return;
        }

        int load = _load;

        try
        {
            IsBusy = true;

            CreateDriveModel form = Form;
            var request = new ListShares.Request(form.Host, form.Username, form.Password);

            Result<List<AvailableShare>> result = await ScopedHandler.HandleAsync((ListShares h) => h.Handle(request));
            if (result.IsFailure)
            {
                await DisplayErrorAsync(result.Error);
                return;
            }

            if (!ReferenceEquals(form, Form))
            {
                return;
            }

            ObservableCollection<ShareOption> shares = [.. result.Value.Select(share => new ShareOption(share))];

            ShareOption? current = shares.FirstOrDefault(share =>
                share.CanSelect && string.Equals(share.Name, Form.Name.Trim(), StringComparison.OrdinalIgnoreCase));

            if (current is not null)
            {
                current.IsSelected = true;
            }

            Shares = shares;
            SharesListed = true;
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
    private async Task SaveAsync()
    {
        if (IsBusy)
        {
            return;
        }

        int load = _load;

        try
        {
            IsBusy = true;

            if (IsMultiShare)
            {
                await SaveSelectedSharesAsync(load);
                return;
            }

            var request = new CreateDrive.Request(
                Form.Letter,
                Form.Host,
                Form.Name,
                Form.Username,
                Form.Password,
                Form.AutoConnect,
                Form.Persistent,
                Form.ConnectByHostname,
                NetworkPin.NetworkId,
                NetworkPin.NetworkName,
                Form.MacAddress,
                Form.RemoteHost,
                Form.Protocol,
                Form.PortNumber);

            Result<Drive> result = await Task.Run(() => ScopedHandler.HandleAsync((CreateDrive h) => h.Handle(request)));
            if (result.IsFailure)
            {
                await DisplayErrorAsync(result.Error);
                return;
            }

            if (load == _load)
            {
                Close();
            }

            WeakReferenceMessenger.Default.Send(new DrivesCreatedMessage([result.Value]));
            WeakReferenceMessenger.Default.Send(new CheckDrivesStatusMessage());
        }
        finally
        {
            if (load == _load)
            {
                IsBusy = false;
            }
        }
    }

    private async Task SaveSelectedSharesAsync(int load)
    {
        string[] names = [.. Shares.Where(share => share.IsSelected).Select(share => share.Name)];

        List<string> letters = LettersFor(names.Length);
        if (letters.Count < names.Length)
        {
            Notifier.Error(AppResources.NotEnoughLetters);
            return;
        }

        var request = new CreateDrives.Request(
            [.. names.Select((name, i) => new CreateDrives.NewDrive(letters[i], Form.Host, name))],
            Form.Username,
            Form.Password,
            Form.AutoConnect,
            Form.Persistent,
            Form.ConnectByHostname,
            NetworkPin.NetworkId,
            NetworkPin.NetworkName,
            Form.MacAddress,
            Form.RemoteHost);

        Result<List<Drive>> result = await Task.Run(() => ScopedHandler.HandleAsync((CreateDrives h) => h.Handle(request)));
        if (result.IsFailure)
        {
            await DisplayErrorAsync(result.Error);
            return;
        }

        if (load == _load)
        {
            Close();
        }

        WeakReferenceMessenger.Default.Send(new DrivesCreatedMessage(result.Value));

        WeakReferenceMessenger.Default.Send(new CheckDrivesStatusMessage());

        await DisplaySuccessAsync(result.Value.Count == 1
                ? AppResources.DriveAddedOne
                : string.Format(AppResources.DrivesAdded, result.Value.Count));
    }

    private List<string> LettersFor(int count)
    {
        List<string> letters = [];

        if (!string.IsNullOrEmpty(Form.Letter))
        {
            letters.Add(Form.Letter);
        }

        letters.AddRange(AvailableLetters
            .Reverse()
            .Where(letter => !string.Equals(letter, Form.Letter, StringComparison.OrdinalIgnoreCase)));

        return [.. letters.Take(count)];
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
                Form.Letter,
                Form.Host,
                Form.Name,
                Form.Username,
                Form.Password,
                Form.ConnectByHostname,
                Form.RemoteHost,
                Form.Protocol,
                Form.PortNumber,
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

            CreateDriveModel form = Form;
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
    private void Close()
    {
        Form = new();
        WeakReferenceMessenger.Default.Send(new CreateDriveMessage(false));
    }

    private void RegisterMessages()
    {
        WeakReferenceMessenger.Default.Register<CreateDriveMessage>(this, async (r, m) =>
        {
            if (!m.Value)
            {
                return;
            }

            int load = ++_load;

            try
            {
                IsBusy = true;
                HideSecrets = true;

                Drive? template = m.TemplateDriveId is Guid templateId
                    ? await Task.Run(() => LoadTemplateAsync(templateId))
                    : null;
                if (load != _load)
                {
                    return;
                }

                Form = template is null ? new() : CreateDriveModel.CopyOf(template);

                NetworkPin.BeginLoad(template?.HomeNetworkId, template?.HomeNetworkName);

                await LoadAvailableLettersAsync(load);
            }
            catch (Exception ex)
            {
                AppLog.For<CreateDriveViewModel>().LogError(ex, "Could not prepare the add-drive sheet.");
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

    private static async Task<Drive?> LoadTemplateAsync(Guid driveId)
    {
        var request = new GetDriveById.Request(driveId);

        Result<Drive> result = await ScopedHandler.HandleAsync((GetDriveById h) => h.Handle(request));

        return result.IsSuccess ? result.Value : null;
    }

    private async Task LoadAvailableLettersAsync(int load)
    {
        Result<List<string>> result = await Task.Run(() => ScopedHandler.HandleAsync(
            (GetAvailableDriveLetters h) => h.Handle()));
        if (result.IsFailure || load != _load)
        {
            return;
        }

        AvailableLetters = new(result.Value);

        if (string.IsNullOrEmpty(Form.Letter) && AvailableLetters.Count > 0)
        {
            Form.Letter = AvailableLetters[^1];
        }
    }
}
