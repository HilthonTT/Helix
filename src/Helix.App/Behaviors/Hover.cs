using Microsoft.Extensions.Logging;
using System.Reflection;

namespace Helix.App.Behaviors;

public static class Hover
{
    private const string RecognizerId = "Helix.Hover";
    private const string BackgroundAnimation = "Helix.Hover.Background";
    private const uint DurationMs = 140;

    public static readonly BindableProperty BackgroundProperty =
        BindableProperty.CreateAttached(
            "Background",
            typeof(Color),
            typeof(Hover),
            null,
            propertyChanged: OnFeedbackChanged);

    public static readonly BindableProperty ScaleProperty =
        BindableProperty.CreateAttached(
            "Scale",
            typeof(double),
            typeof(Hover),
            1d,
            propertyChanged: OnFeedbackChanged);

    public static readonly BindableProperty OpacityProperty =
        BindableProperty.CreateAttached(
            "Opacity",
            typeof(double),
            typeof(Hover),
            1d,
            propertyChanged: OnFeedbackChanged);

    public static readonly BindableProperty CursorProperty =
        BindableProperty.CreateAttached(
            "Cursor",
            typeof(bool),
            typeof(Hover),
            false,
            propertyChanged: OnCursorChanged);

    private static readonly BindableProperty RestingBackgroundProperty =
        BindableProperty.CreateAttached(
            "RestingBackground",
            typeof(Color),
            typeof(Hover),
            null);

    private static readonly BindableProperty RestingOpacityProperty =
        BindableProperty.CreateAttached(
            "RestingOpacity",
            typeof(double?),
            typeof(Hover),
            null);

    public static Color? GetBackground(BindableObject view) => (Color?)view.GetValue(BackgroundProperty);

    public static void SetBackground(BindableObject view, Color? value) => view.SetValue(BackgroundProperty, value);

    public static double GetScale(BindableObject view) => (double)view.GetValue(ScaleProperty);

    public static void SetScale(BindableObject view, double value) => view.SetValue(ScaleProperty, value);

    public static double GetOpacity(BindableObject view) => (double)view.GetValue(OpacityProperty);

    public static void SetOpacity(BindableObject view, double value) => view.SetValue(OpacityProperty, value);

    public static bool GetCursor(BindableObject view) => (bool)view.GetValue(CursorProperty);

    public static void SetCursor(BindableObject view, bool value) => view.SetValue(CursorProperty, value);

    private static void OnFeedbackChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is View view)
        {
            EnsureRecognizer(view);
        }
    }

    private static void EnsureRecognizer(View view)
    {
        bool alreadyAttached = view.GestureRecognizers
            .OfType<PointerGestureRecognizer>()
            .Any(recognizer => recognizer.ClassId == RecognizerId);

        if (alreadyAttached)
        {
            return;
        }

        var pointer = new PointerGestureRecognizer { ClassId = RecognizerId };

        pointer.PointerEntered += OnPointerEntered;
        pointer.PointerExited += OnPointerExited;

        view.GestureRecognizers.Add(pointer);
    }

    private static void OnPointerEntered(object? sender, PointerEventArgs e)
    {
        if (ResolveView(sender) is not View view || !view.IsEnabled)
        {
            return;
        }

        if (GetBackground(view) is Color hovered)
        {
            if (view.GetValue(RestingBackgroundProperty) is not Color resting)
            {
                resting = CurrentBackground(view);
                view.SetValue(RestingBackgroundProperty, resting);
            }

            AnimateBackground(view, resting, hovered, restore: false);
        }

        double scale = GetScale(view);
        if (!IsOne(scale))
        {
            _ = view.ScaleToAsync(scale, DurationMs, Easing.CubicOut);
        }

        double opacity = GetOpacity(view);
        if (!IsOne(opacity))
        {
            view.SetValue(RestingOpacityProperty, view.Opacity);
            _ = view.FadeToAsync(opacity, DurationMs, Easing.CubicOut);
        }
    }

    private static void OnPointerExited(object? sender, PointerEventArgs e)
    {
        if (ResolveView(sender) is not View view)
        {
            return;
        }

        if (view.GetValue(RestingBackgroundProperty) is Color resting)
        {
            AnimateBackground(view, CurrentBackground(view), resting, restore: true);
        }

        if (!IsOne(GetScale(view)))
        {
            _ = view.ScaleToAsync(1d, DurationMs, Easing.CubicOut);
        }

        if (!IsOne(GetOpacity(view)))
        {
            double resume = view.GetValue(RestingOpacityProperty) as double? ?? 1d;
            _ = view.FadeToAsync(resume, DurationMs, Easing.CubicOut);
        }
    }

    private static View? ResolveView(object? sender)
    {
        return sender is GestureRecognizer recognizer ? recognizer.Parent as View : null;
    }

    private static Color CurrentBackground(View view)
    {
        return view.Background is SolidColorBrush brush
            ? brush.Color
            : view.BackgroundColor ?? Colors.Transparent;
    }

    private static void AnimateBackground(View view, Color from, Color to, bool restore)
    {
        view.AbortAnimation(BackgroundAnimation);

        new Animation(
                progress => view.Background = new SolidColorBrush(Lerp(from, to, progress)),
                0d,
                1d)
            .Commit(
                view,
                BackgroundAnimation,
                16,
                DurationMs,
                Easing.CubicOut,
                finished: (_, cancelled) =>
                {
                    if (!restore || cancelled)
                    {
                        return;
                    }

                    view.ClearValue(RestingBackgroundProperty);
                    view.ClearValue(VisualElement.BackgroundProperty);

                    if (view.Background is null && view.BackgroundColor is null && to.Alpha > 0)
                    {
                        view.Background = new SolidColorBrush(to);
                    }
                });
    }

    private static Color Lerp(Color from, Color to, double t)
    {
        return Color.FromRgba(
            from.Red + ((to.Red - from.Red) * t),
            from.Green + ((to.Green - from.Green) * t),
            from.Blue + ((to.Blue - from.Blue) * t),
            from.Alpha + ((to.Alpha - from.Alpha) * t));
    }

    private static bool IsOne(double value) => Math.Abs(value - 1d) < 0.001;

    private static void OnCursorChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is not View view || newValue is not true)
        {
            return;
        }

        ApplyHandCursor(view);

        view.HandlerChanged -= OnHandlerChanged;
        view.HandlerChanged += OnHandlerChanged;
    }

    private static void OnHandlerChanged(object? sender, EventArgs e)
    {
        if (sender is View view && GetCursor(view))
        {
            ApplyHandCursor(view);
        }
    }

#if WINDOWS
    private static readonly PropertyInfo? ProtectedCursor = typeof(Microsoft.UI.Xaml.UIElement)
        .GetProperty("ProtectedCursor", BindingFlags.Instance | BindingFlags.NonPublic);

    private static void ApplyHandCursor(View view)
    {
        if (view.Handler?.PlatformView is not Microsoft.UI.Xaml.UIElement element)
        {
            return;
        }

        try
        {
            ProtectedCursor?.SetValue(
                element,
                Microsoft.UI.Input.InputSystemCursor.Create(Microsoft.UI.Input.InputSystemCursorShape.Hand));
        }
        catch (Exception ex)
        {
            AppLog.For(typeof(Hover)).LogDebug(ex, "Could not set the hand cursor.");
        }
    }
#else
    private static void ApplyHandCursor(View view)
    {
    }
#endif
}
