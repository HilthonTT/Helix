using SkiaSharp;
using System.Globalization;

namespace Helix.App.Controls;

internal sealed class HeatmapChart : ChartCanvas
{
    public static readonly BindableProperty CellsProperty = BindableProperty.Create(
        nameof(Cells),
        typeof(IReadOnlyList<ChartCell>),
        typeof(HeatmapChart),
        null,
        propertyChanged: (bindable, _, _) => ((HeatmapChart)bindable).Replay());

    public static readonly BindableProperty RowLabelsProperty = BindableProperty.Create(
        nameof(RowLabels),
        typeof(IReadOnlyList<string>),
        typeof(HeatmapChart),
        null,
        propertyChanged: (bindable, _, _) => ((HeatmapChart)bindable).InvalidateSurface());

    public static readonly BindableProperty ColumnLabelsProperty = BindableProperty.Create(
        nameof(ColumnLabels),
        typeof(IReadOnlyList<string>),
        typeof(HeatmapChart),
        null,
        propertyChanged: (bindable, _, _) => ((HeatmapChart)bindable).InvalidateSurface());

    private const string FillKey = "Warning";
    private const float AxisWidth = 42;
    private const float LabelHeight = 20;
    private const float Gap = 2;
    private const float Corner = 2;
    private const float FaintestShare = 0.25f;
    private const float DarkShare = 0.6f;

    private SKRect _plot;

    public IReadOnlyList<ChartCell>? Cells
    {
        get => (IReadOnlyList<ChartCell>?)GetValue(CellsProperty);
        set => SetValue(CellsProperty, value);
    }

    public IReadOnlyList<string>? RowLabels
    {
        get => (IReadOnlyList<string>?)GetValue(RowLabelsProperty);
        set => SetValue(RowLabelsProperty, value);
    }

    public IReadOnlyList<string>? ColumnLabels
    {
        get => (IReadOnlyList<string>?)GetValue(ColumnLabelsProperty);
        set => SetValue(ColumnLabelsProperty, value);
    }

    protected override void Draw(SKCanvas canvas, SKRect bounds)
    {
        IReadOnlyList<ChartCell> cells = Cells ?? [];
        IReadOnlyList<string> rows = RowLabels ?? [];
        IReadOnlyList<string> columns = ColumnLabels ?? [];

        _plot = new SKRect(
            bounds.Left + AxisWidth * Density,
            bounds.Top,
            bounds.Right,
            bounds.Bottom - LabelHeight * Density);

        if (_plot.Width <= 0 || _plot.Height <= 0 || rows.Count == 0 || columns.Count == 0)
        {
            return;
        }

        float width = _plot.Width / columns.Count;
        float height = _plot.Height / rows.Count;
        double maximum = cells.Count == 0 ? 0 : cells.Max(cell => cell.Value);

        using SKFont font = Font(11);
        using SKPaint label = new() { IsAntialias = true, Color = Resolve("TextFaint") };
        using SKPaint fill = new() { IsAntialias = true, Style = SKPaintStyle.Fill };
        using SKPaint number = new() { IsAntialias = true };
        using SKPaint outline = new()
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = Math.Max(1, Density),
            Color = Resolve("Text"),
        };

        for (int row = 0; row < rows.Count; row++)
        {
            float middle = _plot.Top + (row + 0.5f) * height + font.Size / 3;

            canvas.DrawText(rows[row], bounds.Left, middle, SKTextAlign.Left, font, label);

            for (int column = 0; column < columns.Count; column++)
            {
                int index = row * columns.Count + column;
                double value = index < cells.Count ? cells[index].Value : 0;
                float share = maximum <= 0 || value <= 0 ? 0 : (float)(value / maximum);

                SKRect tile = new(
                    _plot.Left + column * width,
                    _plot.Top + row * height,
                    _plot.Left + (column + 1) * width - Gap * Density,
                    _plot.Top + (row + 1) * height - Gap * Density);

                fill.Color = Resolve("SurfaceAlt");
                canvas.DrawRoundRect(tile, Corner * Density, Corner * Density, fill);

                if (share > 0)
                {
                    fill.Color = Resolve(FillKey, (FaintestShare + (1 - FaintestShare) * share) * (float)Reveal);
                    canvas.DrawRoundRect(tile, Corner * Density, Corner * Density, fill);

                    string text = value.ToString("0", CultureInfo.CurrentCulture);

                    if (font.MeasureText(text) < tile.Width && font.Size < tile.Height)
                    {
                        number.Color = Resolve(share >= DarkShare ? "Surface" : "Text", (float)Reveal);
                        canvas.DrawText(text, tile.MidX, middle - Gap * Density / 2, SKTextAlign.Center, font, number);
                    }
                }

                if (index == Hovered)
                {
                    canvas.DrawRoundRect(tile, Corner * Density, Corner * Density, outline);
                }
            }
        }

        for (int column = 0; column < columns.Count; column++)
        {
            canvas.DrawText(
                columns[column],
                _plot.Left + column * width,
                bounds.Bottom - 4 * Density,
                SKTextAlign.Left,
                font,
                label);
        }
    }

    protected override int HitTest(Point point)
    {
        int rows = RowLabels?.Count ?? 0;
        int columns = ColumnLabels?.Count ?? 0;
        float x = (float)point.X * Density;
        float y = (float)point.Y * Density;

        if (rows == 0 || columns == 0 || !_plot.Contains(x, y))
        {
            return -1;
        }

        int row = Math.Min(rows - 1, (int)((y - _plot.Top) / _plot.Height * rows));
        int column = Math.Min(columns - 1, (int)((x - _plot.Left) / _plot.Width * columns));

        return row * columns + column;
    }

    protected override string Describe(int index) =>
        Cells is { } cells && index >= 0 && index < cells.Count ? cells[index].Tooltip : string.Empty;
}
