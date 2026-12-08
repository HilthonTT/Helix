using Helix.App.ViewModels.NasSystems;

namespace Helix.App.Views.NasSystems;

public sealed partial class NasHealthCard : ContentView
{
    private readonly NasHealthViewModel _viewModel;

    public NasHealthCard()
    {
        InitializeComponent();

        _viewModel = new NasHealthViewModel();

        BindingContext = _viewModel;

        Hosts.SizeChanged += (_, _) => _viewModel.Fit(Hosts.Width);
    }

    public Task RefreshAsync() => _viewModel.RefreshAsync();
}
