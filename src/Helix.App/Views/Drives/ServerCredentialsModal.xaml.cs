using Helix.App.ViewModels.Drives;

namespace Helix.App.Views.Drives;

public sealed partial class ServerCredentialsModal : ContentView
{
    public ServerCredentialsModal()
    {
        InitializeComponent();

        BindingContext = new ServerCredentialsViewModel();
    }
}
