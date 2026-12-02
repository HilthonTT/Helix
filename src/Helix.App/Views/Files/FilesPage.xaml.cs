using Helix.App.Resources.Languages;
using Helix.App.Services;
using Helix.App.ViewModels.Files;
using Microsoft.Extensions.Logging;

namespace Helix.App.Views.Files;

public sealed partial class FilesPage : ContentPage
{
    public FilesPage()
    {
        InitializeComponent();

        BindingContext = new FilesViewModel();
    }

    protected override async void OnAppearing()
    {
        try
        {
            CompareFolders.ViewModel.LoadCommand.Execute(null);

            if (SyncJobs.ViewModel.LoadCommand.CanExecute(null))
            {
                await SyncJobs.ViewModel.LoadCommand.ExecuteAsync(null);
            }
        }
        catch (Exception ex)
        {
            AppLog.For<FilesPage>().LogError(ex, "Loading the files page failed.");

            Notifier.Error(AppResources.UnexpectedError);
        }
    }
}
