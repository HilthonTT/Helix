namespace Helix.App.Behaviors;

public static class Tap
{
    public static readonly BindableProperty SelectedProperty =
        BindableProperty.CreateAttached(
            "Selected",
            typeof(bool?),
            typeof(Tap),
            null,
            propertyChanged: OnStateChanged);

    public static readonly BindableProperty CheckedProperty =
        BindableProperty.CreateAttached(
            "Checked",
            typeof(bool?),
            typeof(Tap),
            null,
            propertyChanged: OnStateChanged);

    public static bool? GetSelected(BindableObject view) => (bool?)view.GetValue(SelectedProperty);

    public static void SetSelected(BindableObject view, bool? value) => view.SetValue(SelectedProperty, value);

    public static bool? GetChecked(BindableObject view) => (bool?)view.GetValue(CheckedProperty);

    public static void SetChecked(BindableObject view, bool? value) => view.SetValue(CheckedProperty, value);

#if WINDOWS
    private static void OnStateChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is Border { Handler.PlatformView: WinUI.TapPanel panel })
        {
            panel.AnnounceState(oldValue as bool?, newValue as bool?);
        }
    }
#else
    private static void OnStateChanged(BindableObject bindable, object oldValue, object newValue)
    {
    }
#endif
}
