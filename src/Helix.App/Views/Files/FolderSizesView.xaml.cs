using Helix.App.ViewModels.Files;

namespace Helix.App.Views.Files;

public sealed partial class FolderSizesView : ContentView
{
    public FolderSizesView()
    {
        InitializeComponent();

        ViewModel = new FolderSizesViewModel();

        BindingContext = ViewModel;
    }

    public FolderSizesViewModel ViewModel { get; }
}
