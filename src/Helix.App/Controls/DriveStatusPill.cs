using Helix.App.Icons;

namespace Helix.App.Controls;

internal sealed class DriveStatusPill : Border
{
    public static readonly BindableProperty TextProperty = BindableProperty.Create(
        nameof(Text),
        typeof(string),
        typeof(DriveStatusPill),
        string.Empty,
        propertyChanged: (bindable, _, value) => ((DriveStatusPill)bindable)._text.Text = (string)value);

    public static readonly BindableProperty GlyphProperty = BindableProperty.Create(
        nameof(Glyph),
        typeof(string),
        typeof(DriveStatusPill),
        string.Empty,
        propertyChanged: (bindable, _, _) => ((DriveStatusPill)bindable).RenderGlyph());

    public static readonly BindableProperty ToneProperty = BindableProperty.Create(
        nameof(Tone),
        typeof(string),
        typeof(DriveStatusPill),
        Tones.Neutral,
        propertyChanged: (bindable, _, _) => ((DriveStatusPill)bindable).RenderTone());

    public static readonly BindableProperty IsBusyProperty = BindableProperty.Create(
        nameof(IsBusy),
        typeof(bool),
        typeof(DriveStatusPill),
        false,
        propertyChanged: (bindable, _, _) => ((DriveStatusPill)bindable).RenderBusy());

    private const double SpinnerSize = 12;

    private readonly HorizontalStackLayout _content;
    private readonly Label _icon;
    private readonly Label _text;

    private ActivityIndicator? _spinner;

    public DriveStatusPill()
    {
        _icon = new Label { VerticalOptions = LayoutOptions.Center };
        _icon.SetDynamicResource(StyleProperty, "IconSm");

        _text = new Label { FontSize = 12, VerticalOptions = LayoutOptions.Center };

        _content = new HorizontalStackLayout
        {
            Spacing = 8,
            InputTransparent = true,
            Children = { _icon, _text },
        };

        Content = _content;

        RenderTone();
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public string Glyph
    {
        get => (string)GetValue(GlyphProperty);
        set => SetValue(GlyphProperty, value);
    }

    public string Tone
    {
        get => (string)GetValue(ToneProperty);
        set => SetValue(ToneProperty, value);
    }

    public bool IsBusy
    {
        get => (bool)GetValue(IsBusyProperty);
        set => SetValue(IsBusyProperty, value);
    }

    private void RenderGlyph()
    {
        _icon.Text = Glyph;
        _icon.FontSize = Glyph == IconFont.Circle ? 8 : 9;
    }

    private void RenderTone()
    {
        string color = PillLook.Apply(this, Tone);

        _icon.SetDynamicResource(Label.TextColorProperty, color);
        _text.SetDynamicResource(Label.TextColorProperty, color);
    }

    private void RenderBusy()
    {
        if (IsBusy && _spinner is null)
        {
            _spinner = new ActivityIndicator
            {
                WidthRequest = SpinnerSize,
                HeightRequest = SpinnerSize,
                VerticalOptions = LayoutOptions.Center,
            };

            _content.Insert(0, _spinner);
        }

        _icon.IsVisible = !IsBusy;

        if (_spinner is not null)
        {
            _spinner.IsVisible = IsBusy;
            _spinner.IsRunning = IsBusy;
        }
    }
}
