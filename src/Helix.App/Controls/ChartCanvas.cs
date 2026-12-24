using Helix.App.Theming;
using SkiaSharp;
using SkiaSharp.Views.Maui;
using SkiaSharp.Views.Maui.Controls;

namespace Helix.App.Controls;

internal abstract class ChartCanvas : SKCanvasView
{
    private const string RevealAnimation = "Helix.Chart.Reveal";

    private int _hovered = -1;

    protected ChartCanvas()
    {
        Background = Colors.Transparent;
        PaintSurface += OnPaint;

        PointerGestureRecognizer pointer = new();
        pointer.PointerMoved += (_, e) =>
        {
            if (e.GetPosition(this) is Point point)
            {
                Hover(HitTest(point));
            }
        };
        pointer.PointerExited += (_, _) => Hover(-1);
        GestureRecognizers.Add(pointer);

        Loaded += (_, _) =>
        {
            ThemeSwitcher.Changed -= OnThemeChanged;
            ThemeSwitcher.Changed += OnThemeChanged;
            InvalidateSurface();
        };
        Unloaded += (_, _) => ThemeSwitcher.Changed -= OnThemeChanged;
    }

    protected double Reveal { get; private set; } = 1;

    protected int Hovered => _hovered;

    protected float Density { get; private set; } = 1;

    protected abstract void Draw(SKCanvas canvas, SKRect bounds);

    protected abstract int HitTest(Point point);

    protected abstract string Describe(int index);

    protected void Replay()
    {
        Hover(-1);

        this.AbortAnimation(RevealAnimation);

        new Animation(value =>
        {
            Reveal = value;
            InvalidateSurface();
        }, 0, 1, Easing.CubicOut).Commit(this, RevealAnimation, length: 520);
    }

    protected static SKColor Resolve(string key, float alpha = 1)
    {
        Color color = Microsoft.Maui.Controls.Application.Current?.Resources.TryGetValue(key, out object? value) == true
            && value is Color resolved
            ? resolved
            : Colors.Gray;

        return color.WithAlpha(color.Alpha * alpha).ToSKColor();
    }

    protected SKFont Font(float size) => new(SKTypeface.Default, size * Density);

    private void Hover(int index)
    {
        if (index == _hovered)
        {
            return;
        }

        _hovered = index;

        if (index < 0)
        {
            ClearValue(ToolTipProperties.TextProperty);
        }
        else
        {
            ToolTipProperties.SetText(this, Describe(index));
        }

        InvalidateSurface();
    }

    private void OnThemeChanged(object? sender, EventArgs e) =>
        MainThread.BeginInvokeOnMainThread(InvalidateSurface);

    private void OnPaint(object? sender, SKPaintSurfaceEventArgs e)
    {
        SKCanvas canvas = e.Surface.Canvas;
        canvas.Clear(SKColors.Transparent);

        if (Width <= 0 || e.Info.Width <= 0)
        {
            return;
        }

        Density = (float)(e.Info.Width / Width);

        Draw(canvas, new SKRect(0, 0, e.Info.Width, e.Info.Height));
    }
}
