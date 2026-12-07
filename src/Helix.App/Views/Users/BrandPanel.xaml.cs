namespace Helix.App.Views.Users;

public sealed partial class BrandPanel : ContentView
{
    public static readonly BindableProperty VersionProperty = BindableProperty.Create(
        nameof(Version),
        typeof(string),
        typeof(BrandPanel),
        string.Empty,
        propertyChanged: (bindable, _, value) => ((BrandPanel)bindable).VersionLabel.Text = value as string);

    public BrandPanel()
    {
        InitializeComponent();
    }

    public string Version
    {
        get => (string)GetValue(VersionProperty);
        set => SetValue(VersionProperty, value);
    }
}
