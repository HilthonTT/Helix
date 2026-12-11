using SkiaSharp;
using System.Globalization;

namespace Helix.App.Controls;

internal sealed class DonutChart : ChartCanvas
{
    public static readonly BindableProperty SegmentsProperty = BindableProperty.Create(
        nameof(Segments),
        typeof(IReadOnlyList<ChartSegment>),
        typeof(DonutChart),
        null,
        propertyChanged: (bindable, _, _) => ((DonutChart)bindable).Replay());

    public static readonly BindableProperty MaximumProperty = BindableProperty.Create(
        nameof(Maximum),
        typeof(double),
        typeof(DonutChart),
        0d,
        propertyChanged: (bindable, _, _) => ((DonutChart)bindable).InvalidateSurface());

    public static readonly BindableProperty ThicknessProperty = BindableProperty.Create(
        nameof(Thickness),
        typeof(double),
        typeof(DonutChart),
        14d,
        propertyChanged: (bindable, _, _) => ((DonutChart)bindable).InvalidateSurface());

    public static readonly BindableProperty TrackKeyProperty = BindableProperty.Create(
        nameof(TrackKey),
        typeof(string),
        typeof(DonutChart),
        "Border",
        propertyChanged: (bindable, _, _) => ((DonutChart)bindable).InvalidateSurface());

    private const float GapPixels = 2;

    private SKPoint _center;
    private float _radius;
    private float _stroke;

    public IReadOnlyList<ChartSegment>? Segments
    {
        get => (IReadOnlyList<ChartSegment>?)GetValue(SegmentsProperty);
        set => SetValue(SegmentsProperty, value);
    }

    public double Maximum
    {
        get => (double)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public double Thickness
    {
        get => (double)GetValue(ThicknessProperty);
        set => SetValue(ThicknessProperty, value);
    }

    public string TrackKey
    {
        get => (string)GetValue(TrackKeyProperty);
        set => SetValue(TrackKeyProperty, value);
    }

    protected override void Draw(SKCanvas canvas, SKRect bounds)
    {
        _stroke = (float)Thickness * Density;
        _center = new SKPoint(bounds.MidX, bounds.MidY);
        _radius = (Math.Min(bounds.Width, bounds.Height) - _stroke) / 2;

        if (_radius <= 0)
        {
            return;
        }

        SKRect ring = new(_center.X - _radius, _center.Y - _radius, _center.X + _radius, _center.Y + _radius);

        using SKPaint paint = new()
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = _stroke,
        };

        paint.Color = Resolve(TrackKey);
        canvas.DrawOval(ring, paint);

        IReadOnlyList<ChartSegment> segments = Segments ?? [];
        double denominator = Denominator(segments);

        if (denominator <= 0)
        {
            return;
        }

        int visible = segments.Count(segment => segment.Value > 0);
        float gap = visible > 1 ? (float)(GapPixels * Density / _radius * 180 / Math.PI) : 0;
        float start = -90;

        for (int i = 0; i < segments.Count; i++)
        {
            ChartSegment segment = segments[i];
            if (segment.Value <= 0)
            {
                continue;
            }

            float sweep = (float)(segment.Value / denominator * 360 * Reveal);
            float drawn = Math.Max(0, sweep - gap);

            if (drawn > 0)
            {
                paint.Color = Resolve(segment.ColorKey, Hovered >= 0 && Hovered != i ? 0.35f : 1);
                canvas.DrawArc(ring, start + gap / 2, drawn, false, paint);
            }

            start += sweep;
        }
    }

    protected override int HitTest(Point point)
    {
        IReadOnlyList<ChartSegment> segments = Segments ?? [];
        double denominator = Denominator(segments);

        if (denominator <= 0 || _radius <= 0)
        {
            return -1;
        }

        float x = (float)point.X * Density - _center.X;
        float y = (float)point.Y * Density - _center.Y;
        double distance = Math.Sqrt(x * x + y * y);

        if (Math.Abs(distance - _radius) > _stroke / 2)
        {
            return -1;
        }

        double angle = (Math.Atan2(y, x) * 180 / Math.PI + 450) % 360;
        double cursor = 0;

        for (int i = 0; i < segments.Count; i++)
        {
            cursor += segments[i].Value / denominator * 360;
            if (segments[i].Value > 0 && angle < cursor)
            {
                return i;
            }
        }

        return -1;
    }

    protected override string Describe(int index)
    {
        IReadOnlyList<ChartSegment> segments = Segments ?? [];
        if (index < 0 || index >= segments.Count)
        {
            return string.Empty;
        }

        ChartSegment segment = segments[index];
        double share = segment.Value / Math.Max(Denominator(segments), double.Epsilon);

        return string.IsNullOrEmpty(segment.Label)
            ? share.ToString("P0", CultureInfo.CurrentCulture)
            : $"{segment.Label} · {share.ToString("P0", CultureInfo.CurrentCulture)}";
    }

    private double Denominator(IReadOnlyList<ChartSegment> segments) =>
        Math.Max(Maximum, segments.Sum(segment => Math.Max(0, segment.Value)));
}
