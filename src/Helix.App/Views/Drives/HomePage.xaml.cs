using CommunityToolkit.Mvvm.Messaging;
using Helix.App.Messaging.DriveGroups;
using Helix.App.Messaging.Drives;
using Helix.App.Messaging.Schedules;
using Helix.App.Resources.Languages;
using Helix.App.Services;
using Helix.App.ViewModels.Drives;
using Helix.Application.Abstractions.Authentication;
using Helix.Application.Abstractions.Connector;
using Helix.Application.Features.Auditlogs.Commands;
using Helix.Application.Features.Drives.Commands;
using Helix.Application.Features.Drives.Queries;
using Helix.Domain.Drives;
using Microsoft.Extensions.Logging;

namespace Helix.App.Views.Drives;

public sealed partial class HomePage : ContentPage
{
    private const string CreateDrive = "create-drive";
    private const string UpdateDrive = "update-drive";
    private const string DeleteDrive = "delete-drive";
    private const string DiagnoseDrive = "diagnose-drive";
    private const string DriveGroups = "drive-groups";
    private const string Schedules = "schedules";
    private const string AdoptMappings = "adopt-mappings";
    private const string Passphrase = "passphrase";
    private const string ServerCredentials = "server-credentials";

    private static bool _isFirstView = true;
    private static bool _prunedAuditlogs;
    private bool _isInitializing;
    private bool _isVisible;

    private readonly HomeViewModel _viewModel;
    private readonly ModalHost _modals;
    private readonly DriveWatchdog _watchdog;
    private readonly MountReconciler _mountReconciler;
    private readonly TrayIconService _tray;
    private readonly HotkeyService _hotkeys;
    private readonly StorageAlertService _storageAlerts;
    private readonly NasHealthService _nasHealth;
    private readonly ScheduleService _schedules;
    private readonly IdleLockService _idleLock;

    public HomePage()
    {
        InitializeComponent();

        _viewModel = new HomeViewModel();

        BindingContext = _viewModel;

        _watchdog = App.ServiceProvider.GetRequiredService<DriveWatchdog>();
        _mountReconciler = App.ServiceProvider.GetRequiredService<MountReconciler>();
        _tray = App.ServiceProvider.GetRequiredService<TrayIconService>();
        _hotkeys = App.ServiceProvider.GetRequiredService<HotkeyService>();
        _storageAlerts = App.ServiceProvider.GetRequiredService<StorageAlertService>();
        _nasHealth = App.ServiceProvider.GetRequiredService<NasHealthService>();
        _schedules = App.ServiceProvider.GetRequiredService<ScheduleService>();
        _idleLock = App.ServiceProvider.GetRequiredService<IdleLockService>();

        _modals = new ModalHost(BlockScreen);
        _modals.Register(CreateDrive, CreateDriveLayout, CreateDriveView);
        _modals.Register(UpdateDrive, UpdateDriveLayout, UpdateDriveView);
        _modals.Register(DeleteDrive, DeleteDriveLayout, DeleteDriveView);
        _modals.Register(DiagnoseDrive, DiagnoseDriveLayout, DiagnoseDriveView);
        _modals.Register(DriveGroups, DriveGroupsLayout, DriveGroupsView);
        _modals.Register(Schedules, SchedulesLayout, SchedulesView);
        _modals.Register(AdoptMappings, AdoptMappingsLayout, AdoptMappingsView);
        _modals.Register(Passphrase, PassphraseLayout, PassphraseView);
        _modals.Register(ServerCredentials, ServerCredentialsLayout, ServerCredentialsView);
        _modals.Hidden += key =>
        {
            if (key == Passphrase)
            {
                PassphraseView.Cancel();
            }
            else if (key == Schedules)
            {
                WeakReferenceMessenger.Default.Send(new SchedulesHiddenMessage());
            }
        };
        _modals.AttachEscapeToDismiss(this);

        if (!DrivePlatform.SupportsAdoptingMappings)
        {
            DrivesMenu.Remove(AdoptMappingsMenuItem);
        }

        DriveCard.SizeChanged += (_, _) => _viewModel.IsCompact = DriveCard.Width < CompactCardWidth;

        HeaderBar.SizeChanged += (_, _) => ArrangeHeader(HeaderBar.Width);

        RegisterMessages();
    }

    private const double CompactCardWidth = 850;

    private const double StackedHeaderWidth = 600;

    private void ArrangeHeader(double width)
    {
        if (width <= 0)
        {
            return;
        }

        bool stacked = width < StackedHeaderWidth;

        Grid.SetRow(HeaderActions, stacked ? 1 : 0);
        Grid.SetColumn(HeaderActions, stacked ? 0 : 1);
        Grid.SetColumnSpan(HeaderActions, stacked ? 2 : 1);

        HeaderActions.Margin = new Thickness(0, stacked ? 14 : 0, 0, 0);
    }

    private bool _reappearedWhileInitializing;

    protected async override void OnAppearing()
    {
        _isVisible = true;

        if (_isInitializing)
        {
            _reappearedWhileInitializing = true;
            return;
        }

        _isInitializing = true;
        _reappearedWhileInitializing = false;

        ILoggedInUser user = App.ServiceProvider.GetRequiredService<ILoggedInUser>();
        Guid userId = user.UserId;

        try
        {
            _mountReconciler.Start();

            await _viewModel.FetchDrivesAsync();

            await _viewModel.FetchDriveGroupsAsync();

            await _viewModel.FetchStorageForecastsAsync();

            await HandleConnectDrivesOnStartupAsync();

            if (!user.IsLoggedIn || user.UserId != userId)
            {
                return;
            }

            await _viewModel.InitializeCountdownAsync();

            if (!_isVisible)
            {
                _viewModel.PauseCountdown();
            }

            await _watchdog.StartAsync();

            await _tray.StartAsync();

            await _hotkeys.StartAsync();

            _storageAlerts.Start();

            _nasHealth.Start();

            _ = Overview.RefreshNasAsync();

            _ = _viewModel.FetchOverviewAsync(force: true);

            _schedules.Start();

            _idleLock.Start();

            await PruneAuditlogsAsync();

            if (_reappearedWhileInitializing && _isVisible)
            {
                await _viewModel.InitializeCountdownAsync();
            }
        }
        catch (Exception ex)
        {
            AppLog.For<HomePage>().LogError(ex, "Loading the home page failed.");

            Notifier.Error(AppResources.UnexpectedError);
        }
        finally
        {
            _isInitializing = false;

            if (_reappearedWhileInitializing && _isVisible && user.IsLoggedIn && user.UserId != userId)
            {
                OnAppearing();
            }
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();

        _isVisible = false;

        _viewModel.PauseCountdown();

        _ = _modals.HideCurrentAsync();
    }

    internal static void ResetSessionState()
    {
        _isFirstView = true;
        _prunedAuditlogs = false;
    }

    private static async Task PruneAuditlogsAsync()
    {
        if (_prunedAuditlogs)
        {
            return;
        }

        _prunedAuditlogs = true;

        Result<int> result = await ScopedHandler.HandleAsync((PruneAuditlogs h) => h.Handle());
        if (result.IsFailure)
        {
            AppLog.For<HomePage>().LogWarning(
                "Could not prune the audit log: {Reason}",
                result.Error.Description);

            return;
        }

        if (result.Value > 0)
        {
            AppLog.For<HomePage>().LogInformation("Pruned {Count} expired audit entries.", result.Value);
        }
    }

    private async Task HandleConnectDrivesOnStartupAsync()
    {
        if (!_isFirstView)
        {
            return;
        }

        if (_viewModel.ConnectDrivesOnStartupCommand.CanExecute(null))
        {
            _isFirstView = false;

            await _viewModel.ConnectDrivesOnStartupCommand.ExecuteAsync(null);
        }
    }

    private void RegisterMessages()
    {
        WeakReferenceMessenger.Default.Register<CreateDriveMessage>(
            this, async (r, m) => await _modals.ToggleAsync(CreateDrive, m.Value));

        WeakReferenceMessenger.Default.Register<UpdateDriveMessage>(
            this, async (r, m) => await _modals.ToggleAsync(UpdateDrive, m.Value));

        WeakReferenceMessenger.Default.Register<DeleteDriveMessage>(
            this, async (r, m) => await _modals.ToggleAsync(DeleteDrive, m.Value));

        WeakReferenceMessenger.Default.Register<DiagnoseDriveMessage>(
            this, async (r, m) => await _modals.ToggleAsync(DiagnoseDrive, m.Value));

        WeakReferenceMessenger.Default.Register<ServerCredentialsMessage>(
            this, async (r, m) => await _modals.ToggleAsync(ServerCredentials, m.Value));

        WeakReferenceMessenger.Default.Register<DriveGroupsMessage>(
            this, async (r, m) => await _modals.ToggleAsync(DriveGroups, m.Show));

        WeakReferenceMessenger.Default.Register<SchedulesMessage>(
            this, async (r, m) => await _modals.ToggleAsync(Schedules, m.Show));

        WeakReferenceMessenger.Default.Register<AdoptMappingsMessage>(
            this, async (r, m) => await _modals.ToggleAsync(AdoptMappings, m.Value));

        WeakReferenceMessenger.Default.Register<PassphraseRequestMessage>(this, (r, m) =>
        {
            if (_isVisible && !m.HasReceivedResponse)
            {
                m.Reply(AskPassphraseAsync(m.Confirm));
            }
        });
    }

    private async Task<string?> AskPassphraseAsync(bool confirm)
    {
        Task<string?> answer = PassphraseView.AskAsync(confirm);

        await _modals.ShowAsync(Passphrase);

        PassphraseView.FocusPassphrase();

        string? passphrase = await answer;

        if (_modals.IsOpen(Passphrase))
        {
            await _modals.HideAsync(Passphrase);
        }

        return passphrase;
    }

    private async void Preferences_Clicked(object? sender, EventArgs e)
    {
        if (!_viewModel.GoToSettingsCommand.CanExecute(null))
        {
            return;
        }

        try
        {
            await _viewModel.GoToSettingsCommand.ExecuteAsync(null);
        }
        catch (Exception ex)
        {
            AppLog.For<HomePage>().LogError(ex, "Opening the settings failed.");

            Notifier.Error(AppResources.UnexpectedError);
        }
    }

    private void AddDrive_Clicked(object? sender, EventArgs e)
    {
        if (!ModalHost.IsAnyOpen && _viewModel.OpenCreateDriveModalCommand.CanExecute(null))
        {
            _viewModel.OpenCreateDriveModalCommand.Execute(null);
        }
    }

    private void Search_Clicked(object? sender, EventArgs e)
    {
        if (_viewModel.ShowOverview)
        {
            _viewModel.ShowTabCommand.Execute("drives");
        }

        DriveSearch.Focus();
    }

    private void DriveGroups_Clicked(object? sender, EventArgs e)
    {
        if (!ModalHost.IsAnyOpen && _viewModel.OpenDriveGroupsModalCommand.CanExecute(null))
        {
            _viewModel.OpenDriveGroupsModalCommand.Execute(null);
        }
    }

    private void Schedules_Clicked(object? sender, EventArgs e)
    {
        if (!ModalHost.IsAnyOpen && _viewModel.OpenSchedulesModalCommand.CanExecute(null))
        {
            _viewModel.OpenSchedulesModalCommand.Execute(null);
        }
    }

    private void ExportDrives_Clicked(object? sender, EventArgs e)
    {
        if (_viewModel.ExportDrivesCommand.CanExecute(null))
        {
            _viewModel.ExportDrivesCommand.Execute(null);
        }
    }

    private void AdoptMappings_Clicked(object? sender, EventArgs e)
    {
        if (!ModalHost.IsAnyOpen && _viewModel.OpenAdoptMappingsModalCommand.CanExecute(null))
        {
            _viewModel.OpenAdoptMappingsModalCommand.Execute(null);
        }
    }

    private void ImportDrives_Clicked(object? sender, EventArgs e)
    {
        if (_viewModel.ImportDrivesCommand.CanExecute(null))
        {
            _viewModel.ImportDrivesCommand.Execute(null);
        }
    }
}
