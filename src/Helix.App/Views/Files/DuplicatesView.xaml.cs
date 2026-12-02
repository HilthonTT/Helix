using Helix.App.ViewModels.Files;

namespace Helix.App.Views.Files;

public sealed partial class DuplicatesView : ContentView
{
    public DuplicatesView()
    {
        InitializeComponent();

        ViewModel = new DuplicatesViewModel();

        BindingContext = ViewModel;
    }

    public DuplicatesViewModel ViewModel { get; }
}
