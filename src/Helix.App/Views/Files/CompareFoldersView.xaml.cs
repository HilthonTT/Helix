using Helix.App.ViewModels.Files;

namespace Helix.App.Views.Files;

public sealed partial class CompareFoldersView : ContentView
{
    public CompareFoldersView()
    {
        InitializeComponent();

        ViewModel = new CompareFoldersViewModel();

        BindingContext = ViewModel;
    }

    public CompareFoldersViewModel ViewModel { get; }
}
