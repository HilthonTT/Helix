namespace Helix.App.Behaviors;

public static class FieldFocus
{
    private const string FocusedStroke = "Accent";
    private const string RestingStroke = "BorderControl";

    public static readonly BindableProperty EnabledProperty =
        BindableProperty.CreateAttached(
            "Enabled",
            typeof(bool),
            typeof(FieldFocus),
            false,
            propertyChanged: OnEnabledChanged);

    public static bool GetEnabled(BindableObject view) => (bool)view.GetValue(EnabledProperty);

    public static void SetEnabled(BindableObject view, bool value) => view.SetValue(EnabledProperty, value);

    private static void OnEnabledChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is not Entry entry)
        {
            return;
        }

        entry.Focused -= OnFocused;
        entry.Unfocused -= OnUnfocused;

        if (newValue is true)
        {
            entry.Focused += OnFocused;
            entry.Unfocused += OnUnfocused;
        }
    }

    private static void OnFocused(object? sender, FocusEventArgs e) => Paint(sender, FocusedStroke);

    private static void OnUnfocused(object? sender, FocusEventArgs e) => Paint(sender, RestingStroke);

    private static void Paint(object? sender, string stroke)
    {
        Element? parent = (sender as Entry)?.Parent;

        while (parent is Layout)
        {
            parent = parent.Parent;
        }

        if (parent is Border field)
        {
            field.SetDynamicResource(Border.StrokeProperty, stroke);
        }
    }
}
