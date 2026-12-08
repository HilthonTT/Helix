using Microsoft.Maui.Controls.Shapes;

namespace Helix.App.Controls;

internal sealed class Swatch : Border
{
    public static readonly BindableProperty ColorKeyProperty = BindableProperty.Create(
        nameof(ColorKey),
        typeof(string),
        typeof(Swatch),
        "TextFaint",
        propertyChanged: (bindable, _, value) => ((Swatch)bindable).SetDynamicResource(BackgroundColorProperty, (string)value));

    public Swatch()
    {
        WidthRequest = 8;
        HeightRequest = 8;
        StrokeThickness = 0;
        Stroke = Colors.Transparent;
        StrokeShape = new RoundRectangle { CornerRadius = 2 };
        VerticalOptions = LayoutOptions.Center;
        HorizontalOptions = LayoutOptions.Center;

        SetDynamicResource(BackgroundColorProperty, ColorKey);
    }

    public string ColorKey
    {
        get => (string)GetValue(ColorKeyProperty);
        set => SetValue(ColorKeyProperty, value);
    }
}
