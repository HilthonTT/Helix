using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Helix.App.Messaging.NasSystems;
using Helix.App.Models;
using Helix.App.Resources.Languages;
using Helix.App.Services;
using Helix.App.Theming;
using Helix.Application.Abstractions.NasSystems;
using Helix.Application.Features.NasSystems.Commands;
using Helix.Application.Features.NasSystems.Contracts;
using Helix.Application.Features.NasSystems.Queries;
using Helix.Domain.NasSystems;
using Microcharts;
using Microsoft.Extensions.Logging;
using SkiaSharp;
using SkiaSharp.Views.Maui;
using System.Collections.ObjectModel;
using System.Globalization;

namespace Helix.App.ViewModels.NasSystems;

internal sealed partial class NasSystemsViewModel : BaseViewModel
{
    public static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);

    private const int HistoryLength = 60;

    private readonly List<double> _cpuHistory = [];
    private readonly List<double> _memoryHistory = [];
    private readonly SemaphoreSlim _refreshGate = new(1, 1);

    private CancellationTokenSource? _polling;
    private int _selection;

    public NasSystemsViewModel()
    {
        Systems = [];
        Issues = [];
        Pools = [];
        Disks = [];
        Fans = [];

        WeakReferenceMessenger.Default.Register<NasHealthChangedMessage>(this, (r, m) =>
            ((NasSystemsViewModel)r).OnHealthChanged(m.Systems));
    }

    public ObservableCollection<NasSystemOption> Systems { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    public partial NasSystemOption? Selected { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowEmpty))]
    [NotifyPropertyChangedFor(nameof(ShowPicker))]
    public partial bool Loaded { get; set; }

    public bool HasSelection => Selected is not null;

    public bool ShowEmpty => Loaded && !IsDetecting && Systems.Count == 0 && !IsEditing;

    public bool ShowDetecting => IsDetecting && Systems.Count == 0 && !IsEditing;

    public bool ShowPicker => Systems.Count > 1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowEmpty))]
    [NotifyPropertyChangedFor(nameof(ShowDetecting))]
    [NotifyPropertyChangedFor(nameof(IsNotDetecting))]
    public partial bool IsDetecting { get; set; }

    public bool IsNotDetecting => !IsDetecting;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowEmpty))]
    [NotifyPropertyChangedFor(nameof(ShowDetecting))]
    [NotifyPropertyChangedFor(nameof(ShowStatus))]
    [NotifyPropertyChangedFor(nameof(ShowError))]
    [NotifyPropertyChangedFor(nameof(ShowConnecting))]
    public partial bool IsEditing { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EditorSubtitle))]
    [NotifyPropertyChangedFor(nameof(PortPlaceholder))]
    [NotifyPropertyChangedFor(nameof(PasswordPlaceholder))]
    public partial NasSystem? Editing { get; set; }

    public string EditorSubtitle => Editing is null ? string.Empty : $"{Editing.Host} · {VendorName(Editing.Vendor)}";

    [ObservableProperty]
    public partial bool EditUseDriveAccounts { get; set; } = true;

    [ObservableProperty]
    public partial string EditPort { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PortPlaceholder))]
    public partial bool EditUseHttps { get; set; }

    [ObservableProperty]
    public partial string EditUsername { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string EditPassword { get; set; } = string.Empty;

    public string PortPlaceholder => Editing is null
        ? string.Empty
        : string.Format(CultureInfo.CurrentCulture, AppResources.NasPortDefault, Editing.Vendor.DefaultPort(EditUseHttps));

    public string PasswordPlaceholder => Editing?.HasOwnCredentials == true ? AppResources.NasPasswordKeep : string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowStatus))]
    [NotifyPropertyChangedFor(nameof(ShowConnecting))]
    public partial NasSystemReport? Report { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowError))]
    [NotifyPropertyChangedFor(nameof(ShowConnecting))]
    public partial string? StatusError { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanTrustCertificate))]
    [NotifyPropertyChangedFor(nameof(CanUseOtherAccount))]
    public partial string? ChangedCertificate { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EditAction))]
    public partial bool IsNotEncrypted { get; set; }

    public string EditAction => IsNotEncrypted ? AppResources.NasSignInSettings : AppResources.NasUseOtherAccount;

    public bool CanTrustCertificate => ChangedCertificate is not null;

    public bool CanUseOtherAccount => ChangedCertificate is null;

    public bool ShowStatus => !IsEditing && Report is not null && HasSelection;

    public bool ShowError => !IsEditing && StatusError is not null && HasSelection;

    public bool ShowConnecting => !IsEditing && HasSelection && Report is null && StatusError is null;

    public string ErrorTitle => Selected is null
        ? string.Empty
        : string.Format(CultureInfo.CurrentCulture, AppResources.NasUnreachableTitle, Selected.Name);

    [ObservableProperty]
    public partial string Title { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Subtitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string UpdatedText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string CpuText { get; set; } = "–";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CpuGauge))]
    public partial double CpuFraction { get; set; }

    public IReadOnlyList<Helix.App.Controls.ChartSegment> CpuGauge => [new(CpuFraction, "Accent", AppResources.NasCpu)];

    [ObservableProperty]
    public partial string CpuCaption { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string MemoryText { get; set; } = "–";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MemoryGauge))]
    public partial double MemoryFraction { get; set; }

    public IReadOnlyList<Helix.App.Controls.ChartSegment> MemoryGauge => [new(MemoryFraction, "Success", AppResources.NasMemory)];

    [ObservableProperty]
    public partial string MemoryCaption { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string UploadText { get; set; } = "–";

    [ObservableProperty]
    public partial string DownloadText { get; set; } = "–";

    [ObservableProperty]
    public partial string TemperatureText { get; set; } = "–";

    [ObservableProperty]
    public partial string TemperatureCaption { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsHot { get; set; }

    [ObservableProperty]
    public partial string FirmwareText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasFirmwareUpdate { get; set; }

    [ObservableProperty]
    public partial string UpsText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasUps { get; set; }

    [ObservableProperty]
    public partial Chart? CpuChart { get; set; }

    [ObservableProperty]
    public partial Chart? MemoryChart { get; set; }

    public ObservableCollection<NasIssueDisplay> Issues { get; }

    public ObservableCollection<NasPoolDisplay> Pools { get; }

    public ObservableCollection<NasDiskDisplay> Disks { get; }

    public ObservableCollection<NasFanDisplay> Fans { get; }

    [ObservableProperty]
    public partial bool HasIssues { get; set; }

    [ObservableProperty]
    public partial bool HasPools { get; set; }

    [ObservableProperty]
    public partial bool HasDisks { get; set; }

    [ObservableProperty]
    public partial bool HasFans { get; set; }

    public bool HasFansOrUps => HasFans || HasUps;

    partial void OnHasFansChanged(bool value) => OnPropertyChanged(nameof(HasFansOrUps));

    partial void OnHasUpsChanged(bool value) => OnPropertyChanged(nameof(HasFansOrUps));

    partial void OnSelectedChanged(NasSystemOption? value)
    {
        foreach (NasSystemOption option in Systems)
        {
            option.IsSelected = option == value;
        }

        OnPropertyChanged(nameof(ErrorTitle));
        OnPropertyChanged(nameof(ShowStatus));
        OnPropertyChanged(nameof(ShowError));
        OnPropertyChanged(nameof(ShowConnecting));
    }

    public void StartPolling()
    {
        StopPolling();

        var polling = new CancellationTokenSource();
        _polling = polling;

        CancellationToken token = polling.Token;

        _ = Task.Run(() => PollAsync(token), token);
    }

    public void StopPolling()
    {
        CancellationTokenSource? polling = _polling;
        _polling = null;

        if (polling is null)
        {
            return;
        }

        try
        {
            polling.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
        finally
        {
            polling.Dispose();
        }
    }

    [RelayCommand]
    private Task LoadAsync() => ReloadAsync(detect: true, force: false);

    [RelayCommand]
    private async Task SearchAgainAsync()
    {
        if (IsDetecting)
        {
            return;
        }

        await ReloadAsync(detect: true, force: true);
        await RefreshAsync();
    }

    private async Task ReloadAsync(bool detect, bool force)
    {
        if (detect)
        {
            IsDetecting = true;

            try
            {
                NasHealthService service = App.ServiceProvider.GetRequiredService<NasHealthService>();

                Result<NasDetectionReport> detection = await Task.Run(() => service.DetectAsync(force));

                if (detection.IsSuccess && (detection.Value.Found.Count > 0 || detection.Value.Removed > 0))
                {
                    WeakReferenceMessenger.Default.Send(new NasSystemsChangedMessage());
                }
            }
            finally
            {
                IsDetecting = false;
            }
        }

        Result<List<NasSystem>> result = await Task.Run(
            () => ScopedHandler.HandleAsync((GetNasSystems h) => h.Handle()));

        if (result.IsFailure)
        {
            await DisplayErrorAsync(result.Error);
            return;
        }

        Guid? keep = Selected?.Id;

        Systems.Clear();
        foreach (NasSystem system in result.Value)
        {
            Systems.Add(new NasSystemOption(system));
        }

        Loaded = true;
        OnPropertyChanged(nameof(ShowEmpty));
        OnPropertyChanged(nameof(ShowDetecting));
        OnPropertyChanged(nameof(ShowPicker));

        NasSystemOption? next = Systems.FirstOrDefault(option => option.Id == keep) ?? Systems.FirstOrDefault();

        if (next?.Id != Selected?.Id)
        {
            ChangeSelection(next);
        }
        else
        {
            Selected = next;
        }
    }

    private void OnHealthChanged(IReadOnlyList<NasSystemHealth> systems)
    {
        if (!Loaded || IsDetecting)
        {
            return;
        }

        HashSet<Guid> shown = [.. Systems.Select(option => option.Id)];

        if (!shown.SetEquals(systems.Select(system => system.NasSystemId)))
        {
            _ = ReloadAsync(detect: false, force: false);
        }
    }

    [RelayCommand]
    private async Task SelectAsync(NasSystemOption? option)
    {
        if (option is null || option.Id == Selected?.Id)
        {
            return;
        }

        IsEditing = false;
        ChangeSelection(option);

        await RefreshAsync();
    }

    [RelayCommand]
    private void Edit()
    {
        if (Selected?.System is not NasSystem system)
        {
            return;
        }

        Editing = system;
        EditUseHttps = system.UseHttps;
        EditPort = system.Port == system.Vendor.DefaultPort(system.UseHttps)
            ? string.Empty
            : system.Port.ToString(CultureInfo.InvariantCulture);
        EditUseDriveAccounts = !system.HasOwnCredentials && (StatusError is null || IsNotEncrypted);
        EditUsername = system.Username;
        EditPassword = string.Empty;
        IsEditing = true;
    }

    [RelayCommand]
    private void CancelEdit()
    {
        IsEditing = false;
        OnPropertyChanged(nameof(ShowEmpty));
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (IsBusy || Editing is not NasSystem editing)
        {
            return;
        }

        int? port = null;
        if (!string.IsNullOrWhiteSpace(EditPort))
        {
            if (!int.TryParse(EditPort.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int parsed))
            {
                await DisplayErrorAsync(NasSystemErrors.InvalidPort);
                return;
            }

            port = parsed;
        }

        if (!EditUseHttps && !editing.AllowsPlainHttp && !await Confirmation.AskAsync(
            AppResources.NasPlainHttpTitle,
            AppResources.NasPlainHttpConfirm,
            AppResources.NasPlainHttpAccept,
            AppResources.Cancel))
        {
            return;
        }

        try
        {
            IsBusy = true;

            var request = new UpdateNasSystem.Request(
                editing.Id, port, EditUseHttps, EditUseDriveAccounts, EditUsername, EditPassword, AllowPlainHttp: !EditUseHttps);

            Result<NasSystem> result = await Task.Run(
                () => ScopedHandler.HandleAsync((UpdateNasSystem h) => h.Handle(request)));

            if (result.IsFailure)
            {
                await DisplayErrorAsync(result.Error);
                return;
            }

            IsEditing = false;
            EditPassword = string.Empty;

            Notifier.Success(string.Format(CultureInfo.CurrentCulture, AppResources.NasSaved, result.Value.Name));

            WeakReferenceMessenger.Default.Send(new NasSystemsChangedMessage());

            Guid savedId = result.Value.Id;

            await ReloadAsync(detect: false, force: false);

            if (Systems.FirstOrDefault(option => option.Id == savedId) is NasSystemOption saved)
            {
                ChangeSelection(saved);
            }
        }
        catch (Exception ex)
        {
            AppLog.For<NasSystemsViewModel>().LogError(ex, "Saving a NAS failed.");

            Notifier.Error(AppResources.UnexpectedError);
        }
        finally
        {
            IsBusy = false;
        }

        await RefreshAsync();
    }

    [RelayCommand]
    private Task RestartAsync() => PowerAsync(NasPowerAction.Restart);

    [RelayCommand]
    private Task ShutDownAsync() => PowerAsync(NasPowerAction.ShutDown);

    [RelayCommand]
    private Task RetryAsync()
    {
        StatusError = null;

        return RefreshAsync();
    }

    [RelayCommand]
    private async Task TrustCertificateAsync()
    {
        if (Selected is not NasSystemOption option || ChangedCertificate is not string fingerprint || IsBusy)
        {
            return;
        }

        bool confirmed = await Confirmation.AskAsync(
            AppResources.NasTrustCertificate,
            string.Format(
                CultureInfo.CurrentCulture,
                AppResources.NasTrustCertificateConfirm,
                option.Name,
                string.Join(':', fingerprint.Chunk(2).Select(pair => new string(pair)))),
            AppResources.NasTrustCertificate,
            AppResources.Cancel);

        if (!confirmed)
        {
            return;
        }

        try
        {
            IsBusy = true;

            Result result = await Task.Run(() => ScopedHandler.HandleAsync((TrustNasCertificate h) =>
                h.Handle(new TrustNasCertificate.Request(option.Id, fingerprint))));

            if (result.IsFailure)
            {
                await DisplayErrorAsync(result.Error);
                return;
            }
        }
        finally
        {
            IsBusy = false;
        }

        await RetryAsync();
    }

    private async Task PowerAsync(NasPowerAction action)
    {
        if (Selected is not NasSystemOption option || IsBusy)
        {
            return;
        }

        bool restart = action == NasPowerAction.Restart;

        bool confirmed = await Confirmation.AskAsync(
            restart ? AppResources.NasRestart : AppResources.NasShutDown,
            string.Format(CultureInfo.CurrentCulture, restart ? AppResources.NasRestartConfirm : AppResources.NasShutDownConfirm, option.Name),
            restart ? AppResources.NasRestart : AppResources.NasShutDown,
            AppResources.Cancel);

        if (!confirmed)
        {
            return;
        }

        try
        {
            IsBusy = true;

            Result result = await Task.Run(() => ScopedHandler.HandleAsync((PowerNasSystem h) =>
                h.Handle(new PowerNasSystem.Request(option.Id, action))));

            if (result.IsFailure)
            {
                await DisplayErrorAsync(result.Error);
                return;
            }

            Notifier.Success(string.Format(
                CultureInfo.CurrentCulture,
                restart ? AppResources.NasRestartSent : AppResources.NasShutDownSent,
                option.Name));
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static string VendorName(NasVendor vendor) => vendor switch
    {
        NasVendor.Qnap => "QNAP",
        NasVendor.Synology => "Synology",
        NasVendor.Ugreen => "UGREEN",
        _ => vendor.ToString(),
    };

    private void ChangeSelection(NasSystemOption? option)
    {
        Interlocked.Increment(ref _selection);

        _cpuHistory.Clear();
        _memoryHistory.Clear();

        Report = null;
        ChangedCertificate = null;
        IsNotEncrypted = false;
        StatusError = null;
        CpuChart = null;
        MemoryChart = null;

        Selected = option;
    }

    private async Task PollAsync(CancellationToken cancellationToken)
    {
        try
        {
            await MainThread.InvokeOnMainThreadAsync(RefreshAsync);

            using var timer = new PeriodicTimer(PollInterval);

            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                await MainThread.InvokeOnMainThreadAsync(RefreshAsync);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            AppLog.For<NasSystemsViewModel>().LogError(ex, "The NAS monitor stopped polling.");
        }
    }

    private async Task RefreshAsync()
    {
        if (IsEditing || Selected is not NasSystemOption option)
        {
            return;
        }

        if (!await _refreshGate.WaitAsync(0))
        {
            return;
        }

        try
        {
            int selection = Volatile.Read(ref _selection);

            var request = new GetNasSystemStatus.Request(option.Id);

            Result<NasSystemReport> result = await Task.Run(
                () => ScopedHandler.HandleAsync((GetNasSystemStatus h) => h.Handle(request)));

            if (selection != Volatile.Read(ref _selection))
            {
                return;
            }

            if (result.IsFailure)
            {
                ChangedCertificate = result.Error.Code == NasApiErrors.CertificateChanged(string.Empty).Code
                    ? result.Error.Arguments[0] as string
                    : null;
                IsNotEncrypted = result.Error == NasApiErrors.NotEncrypted;
                StatusError = ErrorText.For(result.Error);
                return;
            }

            ChangedCertificate = null;
            IsNotEncrypted = false;
            StatusError = null;
            Apply(result.Value);
        }
        catch (Exception ex)
        {
            AppLog.For<NasSystemsViewModel>().LogError(ex, "Reading the NAS status failed.");
        }
        finally
        {
            _refreshGate.Release();
        }
    }

    private void Apply(NasSystemReport report)
    {
        NasSystemStatus status = report.Status;

        Title = status.DeviceName ?? report.Name;
        Subtitle = string.Join(" · ", new[]
        {
            status.Model,
            status.OsVersion,
            status.Uptime is TimeSpan uptime ? string.Format(CultureInfo.CurrentCulture, AppResources.NasUptime, NasText.Uptime(uptime)) : null,
        }.Where(part => !string.IsNullOrWhiteSpace(part)));
        UpdatedText = string.Format(
            CultureInfo.CurrentCulture,
            AppResources.NasUpdatedAt,
            report.MeasuredOnUtc.ToLocalTime().ToString("T", CultureInfo.CurrentCulture));

        CpuText = NasText.Percent(status.CpuPercent);
        CpuFraction = Math.Clamp((status.CpuPercent ?? 0) / 100d, 0, 1);
        CpuCaption = status.CpuModel ?? string.Empty;

        double? memoryPercent = status.EffectiveMemoryPercent;
        MemoryText = NasText.Percent(memoryPercent);
        MemoryFraction = Math.Clamp((memoryPercent ?? 0) / 100d, 0, 1);
        MemoryCaption = status.MemoryTotalBytes is long total && total > 0
            ? string.Format(
                CultureInfo.CurrentCulture,
                AppResources.NasMemoryUsedOf,
                NasText.Bytes(status.MemoryUsedBytes ?? (long)(total * (memoryPercent ?? 0) / 100d)),
                NasText.Bytes(total))
            : string.Empty;

        UploadText = $"↑ {NasText.Rate(status.UploadBytesPerSecond)}";
        DownloadText = $"↓ {NasText.Rate(status.DownloadBytesPerSecond)}";

        double? hottest = new[] { status.CpuTemperatureCelsius, status.SystemTemperatureCelsius }
            .Concat(status.Disks.Select(disk => disk.TemperatureCelsius))
            .Max();
        TemperatureText = NasText.Temperature(status.SystemTemperatureCelsius ?? status.CpuTemperatureCelsius ?? hottest);
        TemperatureCaption = string.Join(" · ", new[]
        {
            status.CpuTemperatureCelsius is double cpu ? string.Format(CultureInfo.CurrentCulture, AppResources.NasCpuTemperature, NasText.Temperature(cpu)) : null,
            status.Disks.Max(disk => disk.TemperatureCelsius) is double disk ? string.Format(CultureInfo.CurrentCulture, AppResources.NasDiskTemperature, NasText.Temperature(disk)) : null,
        }.Where(part => part is not null));
        IsHot = report.Issues.Any(issue => issue.Kind is Helix.Application.Core.NasSystems.NasIssueKind.CpuHot
            or Helix.Application.Core.NasSystems.NasIssueKind.SystemHot
            or Helix.Application.Core.NasSystems.NasIssueKind.DiskHot);

        HasFirmwareUpdate = status.Firmware?.UpdateAvailable == true;
        FirmwareText = HasFirmwareUpdate
            ? string.Format(CultureInfo.CurrentCulture, AppResources.NasFirmwareUpdate, status.Firmware!.AvailableVersion, status.Firmware.InstalledVersion)
            : string.Empty;

        HasUps = status.Ups is not null;
        UpsText = status.Ups is { } ups
            ? string.Join(" · ", new[]
            {
                ups.Model,
                ups.ChargePercent is int charge ? string.Format(CultureInfo.CurrentCulture, AppResources.NasUpsCharge, charge) : null,
            }.Where(part => !string.IsNullOrWhiteSpace(part)))
            : string.Empty;

        Replace(Issues, report.Issues.Select(issue => new NasIssueDisplay(issue)));
        Replace(Pools, status.Pools.Select(pool => new NasPoolDisplay(pool)));
        Replace(Disks, status.Disks.Select(disk => new NasDiskDisplay(disk)));
        Replace(Fans, status.Fans.Select(fan => new NasFanDisplay(fan)));

        HasIssues = Issues.Count > 0;
        HasPools = Pools.Count > 0;
        HasDisks = Disks.Count > 0;
        HasFans = Fans.Count > 0;

        Record(_cpuHistory, status.CpuPercent);
        Record(_memoryHistory, memoryPercent);

        CpuChart = BuildChart(_cpuHistory, ThemeSwitcher.Palette.Accent.ToSKColor());
        MemoryChart = BuildChart(_memoryHistory, ThemeSwitcher.Palette.Success.ToSKColor());

        Report = report;
    }

    private static void Record(List<double> history, double? value)
    {
        if (value is not double sample)
        {
            return;
        }

        history.Add(Math.Clamp(sample, 0, 100));

        if (history.Count > HistoryLength)
        {
            history.RemoveRange(0, history.Count - HistoryLength);
        }
    }

    private static LineChart? BuildChart(List<double> history, SKColor color)
    {
        if (history.Count < 2)
        {
            return null;
        }

        return new LineChart
        {
            Entries = [.. history.Select(value => new ChartEntry((float)value) { Color = color })],
            LineMode = LineMode.Straight,
            LineSize = 2,
            PointMode = PointMode.None,
            LineAreaAlpha = 40,
            MinValue = 0,
            MaxValue = 100,
            BackgroundColor = SKColors.Transparent,
            LabelTextSize = 0,
            ValueLabelOption = ValueLabelOption.None,
            IsAnimated = false,
            Margin = 2,
        };
    }

    private static void Replace<T>(ObservableCollection<T> target, IEnumerable<T> items)
    {
        target.Clear();

        foreach (T item in items)
        {
            target.Add(item);
        }
    }
}
