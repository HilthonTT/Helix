using Helix.App.ViewModels.Files;

namespace Helix.App.Views.Files;

public sealed partial class SyncJobsView : ContentView
{
    public SyncJobsView()
    {
        InitializeComponent();

        ViewModel = new SyncJobsViewModel();

        BindingContext = ViewModel;
    }

    public SyncJobsViewModel ViewModel { get; }
}
