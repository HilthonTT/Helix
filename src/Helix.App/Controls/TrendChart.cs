using SkiaSharp;
using System.Globalization;

namespace Helix.App.Controls;

internal sealed class TrendChart : ChartCanvas
{
    public static readonly BindableProperty PointsProperty = BindableProperty.Create(
        nameof(Points),
        typeof(IReadOnlyList<ChartPoint>),
        typeof(TrendChart),
        null,
        propertyChanged: (bindable, _, _) => ((TrendChart)bindable).Replay());

    public static readonly BindableProperty ForecastProperty = BindableProperty.Create(
        nameof(Forecast),
        typeof(ChartPoint),
        typeof(TrendChart),
        null,
        propertyChanged: (bindable, _, _) => ((TrendChart)bindable).InvalidateSurface());

    private const string LineKey = "Series1";
    private const string ForecastKey = "Warning";
    private const float AxisWidth = 42;
    private const float LabelHeight = 20;
    private const float LineWidth = 2;
    private const float DotRadius = 4;
    private const float LabelSpacing = 110;
    private const int MaximumGapDays = 3;
    private const int GridSteps = 4;

    private SKRect _plot;

    public IReadOnlyList<ChartPoint>? Points
    {
        get => (IReadOnlyList<ChartPoint>?)GetValue(PointsProperty);
        set => SetValue(PointsProperty, value);
    }

    public ChartPoint? Forecast
    {
        get => (ChartPoint?)GetValue(ForecastProperty);
        set => SetValue(ForecastProperty, value);
    }

    protected override void Draw(SKCanvas canvas, SKRect bounds)
    {
        _plot = new SKRect(
            bounds.Left + AxisWidth * Density,
            bounds.Top + 8 * Density,
            bounds.Right - DotRadius * Density,
            bounds.Bottom - LabelHeight * Density);

        if (_plot.Width <= 0 || _plot.Height <= 0)
        {
            return;
        }

        using SKFont font = Font(11);
        using SKPaint text = new() { IsAntialias = true, Color = Resolve("TextFaint") };

        DrawGrid(canvas, font, text);

        if (Points is not { Count: > 0 } points)
        {
            return;
        }

        DrawDays(canvas, bounds, font, text);

        canvas.Save();
        canvas.ClipRect(new SKRect(
            bounds.Left,
            bounds.Top,
            _plot.Left + (_plot.Width + DotRadius * Density) * (float)Reveal,
            bounds.Bottom));

        DrawForecast(canvas, points[^1]);
        DrawHistory(canvas, points);

        canvas.Restore();

        DrawHovered(canvas, points);
    }

    protected override int HitTest(Point point)
    {
        if (Points is not { Count: > 0 } points)
        {
            return -1;
        }

        float x = (float)point.X * Density;

        if (x < _plot.Left || x > _plot.Right + DotRadius * Density)
        {
            return -1;
        }

        int nearest = 0;

        for (int i = 1; i < points.Count; i++)
        {
            if (Math.Abs(XOf(points[i].Day) - x) < Math.Abs(XOf(points[nearest].Day) - x))
            {
                nearest = i;
            }
        }

        return Forecast is { } forecast && Math.Abs(XOf(forecast.Day) - x) < Math.Abs(XOf(points[nearest].Day) - x)
            ? points.Count
            : nearest;
    }

    protected override string Describe(int index) => At(index)?.Tooltip ?? string.Empty;

    private void DrawGrid(SKCanvas canvas, SKFont font, SKPaint text)
    {
        using SKPaint grid = new() { Color = Resolve("Border"), StrokeWidth = Math.Max(1, Density) };

        for (int i = 0; i <= GridSteps; i++)
        {
            double value = (double)i / GridSteps;
            float y = YOf(value);

            canvas.DrawLine(_plot.Left, y, _plot.Right, y, grid);
            canvas.DrawText(
                value.ToString("P0", CultureInfo.CurrentCulture),
                _plot.Left - 8 * Density,
                y + font.Size / 3,
                SKTextAlign.Right,
                font,
                text);
        }
    }

    private void DrawDays(SKCanvas canvas, SKRect bounds, SKFont font, SKPaint text)
    {
        (DateOnly first, int span) = Range();

        int labels = Math.Clamp((int)(_plot.Width / (LabelSpacing * Density)), 1, Math.Max(1, span));
        string pattern = CultureInfo.CurrentCulture.DateTimeFormat.MonthDayPattern.Replace("MMMM", "MMM", StringComparison.Ordinal);

        for (int i = 0; i <= labels; i++)
        {
            DateOnly day = first.AddDays((int)Math.Round((double)span * i / labels));

            SKTextAlign align = span == 0 ? SKTextAlign.Center
                : i == 0 ? SKTextAlign.Left
                : i == labels ? SKTextAlign.Right
                : SKTextAlign.Center;

            canvas.DrawText(
                day.ToString(pattern, CultureInfo.CurrentCulture),
                XOf(day),
                bounds.Bottom - 4 * Density,
                align,
                font,
                text);

            if (span == 0)
            {
                return;
            }
        }
    }

    private void DrawForecast(SKCanvas canvas, ChartPoint last)
    {
        if (Forecast is not { } forecast)
        {
            return;
        }

        using SKPathEffect dashes = SKPathEffect.CreateDash([5 * Density, 4 * Density], 0);
        using SKPaint line = Stroke(ForecastKey);
        line.PathEffect = dashes;

        canvas.DrawLine(XOf(last.Day), YOf(last.Value), XOf(forecast.Day), YOf(forecast.Value), line);
    }

    private void DrawHistory(SKCanvas canvas, IReadOnlyList<ChartPoint> points)
    {
        using SKPaint line = Stroke(LineKey);
        using SKPaint area = new() { IsAntialias = true, Style = SKPaintStyle.Fill, Color = Resolve(LineKey, 0.16f) };
        using SKPaint gap = new() { IsAntialias = true, Color = Resolve("TextFaint"), StrokeWidth = Math.Max(1, Density) };
        using SKPathEffect dots = SKPathEffect.CreateDash([2 * Density, 3 * Density], 0);
        gap.PathEffect = dots;

        int start = 0;

        for (int i = 1; i <= points.Count; i++)
        {
            bool isEnd = i == points.Count;

            if (!isEnd && points[i].Day.DayNumber - points[i - 1].Day.DayNumber <= MaximumGapDays)
            {
                continue;
            }

            DrawRun(canvas, points, start, i - 1, line, area);

            if (!isEnd)
            {
                canvas.DrawLine(
                    XOf(points[i - 1].Day),
                    YOf(points[i - 1].Value),
                    XOf(points[i].Day),
                    YOf(points[i].Value),
                    gap);
            }

            start = i;
        }
    }

    private void DrawRun(SKCanvas canvas, IReadOnlyList<ChartPoint> points, int from, int to, SKPaint line, SKPaint area)
    {
        if (from == to)
        {
            using SKPaint dot = new() { IsAntialias = true, Color = line.Color };
            canvas.DrawCircle(XOf(points[from].Day), YOf(points[from].Value), DotRadius * Density / 1.5f, dot);

            return;
        }

        SKPoint[] run = [.. Enumerable.Range(from, to - from + 1).Select(i => new SKPoint(XOf(points[i].Day), YOf(points[i].Value)))];

        using SKPathBuilder fill = new();
        fill.AddPoly([new SKPoint(run[0].X, _plot.Bottom), .. run, new SKPoint(run[^1].X, _plot.Bottom)], close: true);
        using SKPath fillPath = fill.Detach();
        canvas.DrawPath(fillPath, area);

        using SKPathBuilder stroke = new();
        stroke.AddPoly(run, close: false);
        using SKPath strokePath = stroke.Detach();
        canvas.DrawPath(strokePath, line);
    }

    private void DrawHovered(SKCanvas canvas, IReadOnlyList<ChartPoint> points)
    {
        if (At(Hovered) is not { } point)
        {
            return;
        }

        float x = XOf(point.Day);
        float y = YOf(point.Value);

        using SKPaint guide = new() { Color = Resolve("BorderStrong"), StrokeWidth = Math.Max(1, Density) };
        canvas.DrawLine(x, _plot.Top, x, _plot.Bottom, guide);

        using SKPaint dot = new() { IsAntialias = true, Color = Resolve("Surface") };
        canvas.DrawCircle(x, y, (DotRadius + 2) * Density, dot);
        dot.Color = Resolve(Hovered < points.Count ? LineKey : ForecastKey);
        canvas.DrawCircle(x, y, DotRadius * Density, dot);
    }

    private SKPaint Stroke(string key) => new()
    {
        IsAntialias = true,
        Style = SKPaintStyle.Stroke,
        StrokeWidth = LineWidth * Density,
        StrokeJoin = SKStrokeJoin.Round,
        StrokeCap = SKStrokeCap.Round,
        Color = Resolve(key),
    };

    private ChartPoint? At(int index) => Points is not { } points || index < 0
        ? null
        : index < points.Count ? points[index]
        : index == points.Count ? Forecast
        : null;

    private (DateOnly First, int Span) Range()
    {
        if (Points is not { Count: > 0 } points)
        {
            return (default, 0);
        }

        DateOnly first = points[0].Day;
        DateOnly last = Forecast?.Day ?? points[^1].Day;

        return (first, last.DayNumber - first.DayNumber);
    }

    private float XOf(DateOnly day)
    {
        (DateOnly first, int span) = Range();

        return span <= 0
            ? _plot.MidX
            : _plot.Left + (float)(day.DayNumber - first.DayNumber) / span * _plot.Width;
    }

    private float YOf(double value) => _plot.Bottom - (float)Math.Clamp(value, 0, 1) * _plot.Height;
}
