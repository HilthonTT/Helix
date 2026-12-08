using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Helix.App.Messaging.Navigation;
using Helix.App.Messaging.NasSystems;
using Helix.App.Models;
using Helix.App.Services;
using Helix.Application.Features.NasSystems.Contracts;
using Microsoft.Extensions.Logging;
using System.Collections.ObjectModel;

namespace Helix.App.ViewModels.NasSystems;

internal sealed partial class NasHealthViewModel : ObservableObject
{
    private readonly NasHealthService _service;

    public NasHealthViewModel()
    {
        _service = App.ServiceProvider.GetRequiredService<NasHealthService>();

        Rows = [];
        CardWidth = 300;

        WeakReferenceMessenger.Default.Register<NasHealthChangedMessage>(this, (r, m) =>
            ((NasHealthViewModel)r).Show(m.Systems));

        if (_service.Latest is { } latest)
        {
            Show(latest);
        }
    }

    public ObservableCollection<NasHealthRowDisplay> Rows { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowEmpty))]
    public partial bool HasSystems { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowEmpty))]
    public partial bool Loaded { get; set; }

    public bool ShowEmpty => Loaded && !HasSystems;

    [ObservableProperty]
    public partial double CardWidth { get; set; }

    public void Fit(double width)
    {
        const double minimum = 290;
        const double spacing = 16;

        if (width <= 0)
        {
            return;
        }

        int columns = Math.Max(1, (int)((width + spacing) / (minimum + spacing)));
        double fitted = Math.Floor((width - spacing * (columns - 1)) / columns) - 1;

        if (Math.Abs(fitted - CardWidth) >= 1)
        {
            CardWidth = fitted;
        }
    }

    public Task RefreshAsync() => _service.RefreshIfStaleAsync();

    [RelayCommand]
    private async Task OpenAsync()
    {
        try
        {
            await Shell.Current.GoToAsync($"//{PageNames.NasSystemsPage}");

            WeakReferenceMessenger.Default.Send(new PageChangedMessage(PageNames.NasSystemsPage));
        }
        catch (Exception ex)
        {
            AppLog.For<NasHealthViewModel>().LogError(ex, "The NAS monitor could not be opened from the dashboard.");
        }
    }

    private void Show(IReadOnlyList<NasSystemHealth> systems)
    {
        Rows.Clear();

        foreach (NasSystemHealth system in systems)
        {
            Rows.Add(new NasHealthRowDisplay(system));
        }

        HasSystems = Rows.Count > 0;
        Loaded = true;
    }
}
