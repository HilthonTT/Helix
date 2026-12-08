namespace Helix.App.Views.Drives;

public sealed partial class DashboardOverview : ContentView
{
    public DashboardOverview()
    {
        InitializeComponent();
    }

    public Task RefreshNasAsync() => NasHealth.RefreshAsync();
}
