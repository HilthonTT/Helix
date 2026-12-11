using SkiaSharp;
using System.Globalization;

namespace Helix.App.Controls;

internal sealed class StackedBarChart : ChartCanvas
{
    public static readonly BindableProperty ColumnsProperty = BindableProperty.Create(
        nameof(Columns),
        typeof(IReadOnlyList<ChartColumn>),
        typeof(StackedBarChart),
        null,
        propertyChanged: (bindable, _, _) => ((StackedBarChart)bindable).Replay());

    public static readonly BindableProperty SeriesKeysProperty = BindableProperty.Create(
        nameof(SeriesKeys),
        typeof(IReadOnlyList<string>),
        typeof(StackedBarChart),
        null,
        propertyChanged: (bindable, _, _) => ((StackedBarChart)bindable).InvalidateSurface());

    private const float AxisWidth = 30;
    private const float LabelHeight = 20;
    private const float MaxBarWidth = 22;
    private const float Gap = 2;
    private const float Corner = 4;

    private SKRect _plot;
    private float _slot;

    public IReadOnlyList<ChartColumn>? Columns
    {
        get => (IReadOnlyList<ChartColumn>?)GetValue(ColumnsProperty);
        set => SetValue(ColumnsProperty, value);
    }

    public IReadOnlyList<string>? SeriesKeys
    {
        get => (IReadOnlyList<string>?)GetValue(SeriesKeysProperty);
        set => SetValue(SeriesKeysProperty, value);
    }

    protected override void Draw(SKCanvas canvas, SKRect bounds)
    {
        IReadOnlyList<ChartColumn> columns = Columns ?? [];
        IReadOnlyList<string> keys = SeriesKeys ?? [];

        _plot = new SKRect(
            bounds.Left + AxisWidth * Density,
            bounds.Top + 6 * Density,
            bounds.Right,
            bounds.Bottom - LabelHeight * Density);

        if (_plot.Width <= 0 || _plot.Height <= 0)
        {
            return;
        }

        (double top, double step) = Ticks(columns.Count == 0 ? 0 : columns.Max(column => column.Total));

        using SKFont font = Font(11);
        using SKPaint text = new() { IsAntialias = true, Color = Resolve("TextFaint") };
        using SKPaint grid = new() { IsAntialias = true, Color = Resolve("Border"), StrokeWidth = Math.Max(1, Density) };

        for (double tick = 0; tick <= top + step / 2; tick += step)
        {
            float y = _plot.Bottom - (float)(tick / top) * _plot.Height;
            canvas.DrawLine(_plot.Left, y, _plot.Right, y, grid);
            canvas.DrawText(
                tick.ToString("0", CultureInfo.CurrentCulture),
                _plot.Left - 8 * Density,
                y + font.Size / 3,
                SKTextAlign.Right,
                font,
                text);
        }

        if (columns.Count == 0)
        {
            return;
        }

        _slot = _plot.Width / columns.Count;
        float barWidth = Math.Min(MaxBarWidth * Density, _slot * 0.58f);

        using SKPaint fill = new() { IsAntialias = true, Style = SKPaintStyle.Fill };

        if (Hovered >= 0 && Hovered < columns.Count)
        {
            fill.Color = Resolve("SurfaceHover");
            canvas.DrawRoundRect(
                new SKRect(_plot.Left + Hovered * _slot, _plot.Top, _plot.Left + (Hovered + 1) * _slot, _plot.Bottom),
                Corner * Density,
                Corner * Density,
                fill);
        }

        float labelWidth = font.MeasureText("00/00") + 8 * Density;
        int every = Math.Max(1, (int)Math.Ceiling(labelWidth / _slot));

        for (int i = 0; i < columns.Count; i++)
        {
            ChartColumn column = columns[i];
            float centerX = _plot.Left + _slot * (i + 0.5f);
            float left = centerX - barWidth / 2;
            float right = centerX + barWidth / 2;
            float baseline = _plot.Bottom;

            int last = LastFilled(column);

            for (int s = 0; s <= last; s++)
            {
                double value = column.Values[s];
                if (value <= 0)
                {
                    continue;
                }

                float height = (float)(value / top * _plot.Height * Reveal);
                float segmentTop = baseline - height;
                float drawnBottom = baseline - (baseline < _plot.Bottom ? Gap * Density : 0);

                if (drawnBottom <= segmentTop)
                {
                    baseline = segmentTop;
                    continue;
                }

                fill.Color = Resolve(s < keys.Count ? keys[s] : "TextFaint");

                if (s == last)
                {
                    float radius = Math.Min(Corner * Density, Math.Max(0, drawnBottom - segmentTop) / 2);
                    canvas.DrawRoundRect(new SKRect(left, segmentTop, right, drawnBottom), radius, radius, fill);
                    canvas.DrawRect(new SKRect(left, Math.Min(drawnBottom, segmentTop + radius), right, drawnBottom), fill);
                }
                else
                {
                    canvas.DrawRect(new SKRect(left, segmentTop, right, drawnBottom), fill);
                }

                baseline = segmentTop;
            }

            if ((columns.Count - 1 - i) % every == 0)
            {
                text.Color = Resolve(i == Hovered ? "TextMuted" : "TextFaint");
                canvas.DrawText(column.Label, centerX, bounds.Bottom - 4 * Density, SKTextAlign.Center, font, text);
            }
        }
    }

    protected override int HitTest(Point point)
    {
        IReadOnlyList<ChartColumn> columns = Columns ?? [];
        float x = (float)point.X * Density;

        if (columns.Count == 0 || _slot <= 0 || x < _plot.Left || x > _plot.Right)
        {
            return -1;
        }

        return Math.Clamp((int)((x - _plot.Left) / _slot), 0, columns.Count - 1);
    }

    protected override string Describe(int index)
    {
        IReadOnlyList<ChartColumn> columns = Columns ?? [];

        return index >= 0 && index < columns.Count ? columns[index].Tooltip : string.Empty;
    }

    private static int LastFilled(ChartColumn column)
    {
        for (int s = column.Values.Count - 1; s >= 0; s--)
        {
            if (column.Values[s] > 0)
            {
                return s;
            }
        }

        return -1;
    }

    private static (double Top, double Step) Ticks(double maximum)
    {
        if (maximum <= 0)
        {
            return (4, 2);
        }

        double rough = maximum / 3;
        double magnitude = Math.Pow(10, Math.Floor(Math.Log10(rough)));
        double step = new[] { 1d, 2d, 5d, 10d }.Select(factor => factor * magnitude).First(candidate => candidate >= rough);
        step = Math.Max(1, Math.Ceiling(step));

        return (Math.Ceiling(maximum / step) * step, step);
    }
}
