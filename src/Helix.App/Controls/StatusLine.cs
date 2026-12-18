namespace Helix.App.Controls;

internal sealed class StatusLine : Grid
{
    public static readonly BindableProperty GlyphProperty = BindableProperty.Create(
        nameof(Glyph),
        typeof(string),
        typeof(StatusLine),
        string.Empty,
        propertyChanged: (bindable, _, value) => ((StatusLine)bindable)._icon.Text = (string)value);

    public static readonly BindableProperty TextProperty = BindableProperty.Create(
        nameof(Text),
        typeof(string),
        typeof(StatusLine),
        string.Empty,
        propertyChanged: (bindable, _, value) => ((StatusLine)bindable)._text.Text = (string)value);

    public static readonly BindableProperty CountProperty = BindableProperty.Create(
        nameof(Count),
        typeof(int),
        typeof(StatusLine),
        0,
        propertyChanged: (bindable, _, _) => ((StatusLine)bindable).Render());

    public static readonly BindableProperty ColorKeyProperty = BindableProperty.Create(
        nameof(ColorKey),
        typeof(string),
        typeof(StatusLine),
        "Text",
        propertyChanged: (bindable, _, _) => ((StatusLine)bindable).Render());

    private const string IdleColorKey = "TextFaint";

    private readonly Label _icon;
    private readonly Label _text;
    private readonly Label _count;

    public StatusLine()
    {
        ColumnDefinitions = [new(new GridLength(16)), new(GridLength.Star), new(GridLength.Auto)];
        ColumnSpacing = 10;
        MinimumHeightRequest = 22;

        _icon = new Label
        {
            FontFamily = "FontAwesome",
            FontSize = 12,
            LineHeight = 1,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalOptions = LayoutOptions.Center,
        };

        _text = new Label
        {
            FontSize = 12,
            MaxLines = 1,
            LineBreakMode = LineBreakMode.TailTruncation,
            VerticalOptions = LayoutOptions.Center,
        };
        _text.SetDynamicResource(Label.TextColorProperty, "TextMuted");

        _count = new Label
        {
            FontFamily = "SpaceMonoBold",
            FontSize = 14,
            VerticalOptions = LayoutOptions.Center,
        };

        this.Add(_icon, 0);
        this.Add(_text, 1);
        this.Add(_count, 2);

        Render();
    }

    public string Glyph
    {
        get => (string)GetValue(GlyphProperty);
        set => SetValue(GlyphProperty, value);
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public new int Count
    {
        get => (int)GetValue(CountProperty);
        set => SetValue(CountProperty, value);
    }

    public string ColorKey
    {
        get => (string)GetValue(ColorKeyProperty);
        set => SetValue(ColorKeyProperty, value);
    }

    private void Render()
    {
        bool isIdle = Count == 0;

        _count.Text = Count.ToString(System.Globalization.CultureInfo.CurrentCulture);
        _count.SetDynamicResource(Label.TextColorProperty, isIdle ? IdleColorKey : "Text");
        _icon.SetDynamicResource(Label.TextColorProperty, isIdle ? IdleColorKey : ColorKey);
    }
}
