using Helix.App.Resources.Languages;
using Helix.App.Services;
using Helix.App.ViewModels.NasSystems;
using Microsoft.Extensions.Logging;

namespace Helix.App.Views.NasSystems;

public sealed partial class NasSystemsPage : ContentPage
{
    private readonly NasSystemsViewModel _viewModel;

    public NasSystemsPage()
    {
        InitializeComponent();

        _viewModel = new NasSystemsViewModel();

        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        try
        {
            await _viewModel.LoadCommand.ExecuteAsync(null);

            _viewModel.StartPolling();
        }
        catch (Exception ex)
        {
            AppLog.For<NasSystemsPage>().LogError(ex, "Loading the NAS monitor failed.");

            Notifier.Error(AppResources.UnexpectedError);
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();

        _viewModel.StopPolling();
    }
}
