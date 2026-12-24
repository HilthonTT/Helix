namespace Helix.App.Controls;

internal sealed class StatusPill : ContentView
{
    public static readonly BindableProperty TextProperty = BindableProperty.Create(
        nameof(Text),
        typeof(string),
        typeof(StatusPill),
        string.Empty,
        propertyChanged: (bindable, _, value) => ((StatusPill)bindable)._label.Text = (string)value);

    public static readonly BindableProperty ToneProperty = BindableProperty.Create(
        nameof(Tone),
        typeof(string),
        typeof(StatusPill),
        Tones.Neutral,
        propertyChanged: (bindable, _, _) => ((StatusPill)bindable).Render());

    private readonly Border _border;
    private readonly Label _label;

    public StatusPill()
    {
        _label = new Label
        {
            FontSize = 11,
            FontFamily = "OpenSansSemibold",
            VerticalOptions = LayoutOptions.Center,
        };

        _border = new Border { Content = _label };

        Content = _border;
        HorizontalOptions = LayoutOptions.Start;
        VerticalOptions = LayoutOptions.Center;

        Render();
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public string Tone
    {
        get => (string)GetValue(ToneProperty);
        set => SetValue(ToneProperty, value);
    }

    private void Render() =>
        _label.SetDynamicResource(Label.TextColorProperty, PillLook.Apply(_border, Tone));
}
