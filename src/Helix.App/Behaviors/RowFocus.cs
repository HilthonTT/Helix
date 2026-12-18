using Microsoft.Extensions.Logging;

namespace Helix.App.Behaviors;

internal static class RowFocus
{
    public static readonly BindableProperty OwnerProperty =
        BindableProperty.CreateAttached(
            "Owner",
            typeof(object),
            typeof(RowFocus),
            null,
            propertyChanged: OnOwnerChanged);

    public static object? GetOwner(BindableObject view) => view.GetValue(OwnerProperty);

    public static void SetOwner(BindableObject view, object? value) => view.SetValue(OwnerProperty, value);

    public static bool IsInsideRow(Element element)
    {
        for (Element? parent = element.Parent; parent is not null; parent = parent.Parent)
        {
            if (GetOwner(parent) is not null)
            {
                return true;
            }
        }

        return false;
    }

    private static void OnOwnerChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is not VisualElement element)
        {
            return;
        }

        Attach(element);

        element.HandlerChanged -= OnHandlerChanged;
        element.HandlerChanged += OnHandlerChanged;
    }

    private static void OnHandlerChanged(object? sender, EventArgs e)
    {
        if (sender is VisualElement element)
        {
            Attach(element);
        }
    }

#if WINDOWS
    private const string FocusedState = "Focused";

    private const string NormalState = "Normal";

    private static void Attach(VisualElement element)
    {
        if (element.Handler?.PlatformView is not Microsoft.UI.Xaml.UIElement platform)
        {
            return;
        }

        try
        {
            platform.IsTabStop = true;

            Rows.Remove(platform);
            Rows.Add(platform, element);

            platform.KeyDown -= OnKeyDown;
            platform.KeyDown += OnKeyDown;

            platform.GotFocus -= OnGotFocus;
            platform.GotFocus += OnGotFocus;

            platform.LostFocus -= OnLostFocus;
            platform.LostFocus += OnLostFocus;
        }
        catch (Exception ex)
        {
            AppLog.For(typeof(RowFocus)).LogDebug(ex, "Could not make a row focusable.");
        }
    }

    private static void OnGotFocus(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) =>
        SetState(sender, FocusedState);

    private static void OnLostFocus(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) =>
        SetState(sender, NormalState);

    private static void SetState(object sender, string state)
    {
        if (Owning(sender) is VisualElement element)
        {
            VisualStateManager.GoToState(element, state);
        }
    }

    private static void OnKeyDown(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
    {
        switch (e.Key)
        {
            case Windows.System.VirtualKey.Up:
                e.Handled = MoveToRow(sender, step: -1);
                return;

            case Windows.System.VirtualKey.Down:
                e.Handled = MoveToRow(sender, step: 1);
                return;
        }

        if (Owning(sender) is not VisualElement element || GetOwner(element) is not IRowKeys row)
        {
            return;
        }

        bool control = IsDown(Windows.System.VirtualKey.Control);
        bool shift = IsDown(Windows.System.VirtualKey.Shift);

        RowKey? key = e.Key switch
        {
            Windows.System.VirtualKey.Enter when !control => RowKey.Activate,
            Windows.System.VirtualKey.Space when !control => RowKey.Select,
            Windows.System.VirtualKey.Delete when !control => RowKey.Delete,
            Windows.System.VirtualKey.F2 when !control => RowKey.Edit,
            Windows.System.VirtualKey.D when control && shift => RowKey.Duplicate,
            Windows.System.VirtualKey.D when control => RowKey.Diagnose,
            Windows.System.VirtualKey.O when control => RowKey.Open,
            Windows.System.VirtualKey.W when control => RowKey.Wake,
            _ => null,
        };

        if (key is null)
        {
            return;
        }

        e.Handled = row.OnRowKey(key.Value);
    }

    private static bool MoveToRow(object sender, int step)
    {
        if (sender is not Microsoft.UI.Xaml.FrameworkElement current || ListAround(current) is not { } list)
        {
            return false;
        }

        double from = TopOf(current, list);

        Microsoft.UI.Xaml.FrameworkElement? next = Descendants(list)
            .OfType<Microsoft.UI.Xaml.FrameworkElement>()
            .Where(element => element.ActualHeight > 0 && Rows.TryGetValue(element, out _))
            .Select(element => (Element: element, Distance: (TopOf(element, list) - from) * step))
            .Where(row => row.Distance > 1 && row.Distance < current.ActualHeight * NeighborReach)
            .OrderBy(row => row.Distance)
            .Select(row => row.Element)
            .FirstOrDefault();

        if (next is not null)
        {
            next.Focus(Microsoft.UI.Xaml.FocusState.Keyboard);
            next.StartBringIntoView();
        }

        return true;
    }

    private const int NeighborReach = 3;

    private static double TopOf(Microsoft.UI.Xaml.UIElement element, Microsoft.UI.Xaml.UIElement list) =>
        element.TransformToVisual(list).TransformPoint(default).Y;

    private static Microsoft.UI.Xaml.UIElement? ListAround(Microsoft.UI.Xaml.DependencyObject row)
    {
        for (Microsoft.UI.Xaml.DependencyObject? element = row;
             element is not null;
             element = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(element))
        {
            if (element is Microsoft.UI.Xaml.Controls.ScrollViewer or Microsoft.UI.Xaml.Controls.ScrollView)
            {
                return (Microsoft.UI.Xaml.UIElement)element;
            }
        }

        return null;
    }

    private static IEnumerable<Microsoft.UI.Xaml.DependencyObject> Descendants(Microsoft.UI.Xaml.DependencyObject element)
    {
        int count = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(element);

        for (int i = 0; i < count; i++)
        {
            Microsoft.UI.Xaml.DependencyObject child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(element, i);

            yield return child;

            foreach (Microsoft.UI.Xaml.DependencyObject inner in Descendants(child))
            {
                yield return inner;
            }
        }
    }

    private static bool IsDown(Windows.System.VirtualKey key)
    {
        try
        {
            return Microsoft.UI.Input.InputKeyboardSource
                .GetKeyStateForCurrentThread(key)
                .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);
        }
        catch (Exception ex)
        {
            AppLog.For(typeof(RowFocus)).LogDebug(ex, "Could not read the keyboard modifiers.");

            return false;
        }
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<
        Microsoft.UI.Xaml.UIElement,
        VisualElement> Rows = [];

    private static VisualElement? Owning(object sender) =>
        sender is Microsoft.UI.Xaml.UIElement platform && Rows.TryGetValue(platform, out VisualElement? element)
            ? element
            : null;
#else
    private static void Attach(VisualElement element)
    {
    }
#endif
}
