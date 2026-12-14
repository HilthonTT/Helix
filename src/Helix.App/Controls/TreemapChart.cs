using Helix.App.Models;
using SkiaSharp;
using System.Globalization;
using System.Windows.Input;

namespace Helix.App.Controls;

internal sealed class TreemapChart : ChartCanvas
{
    public static readonly BindableProperty ItemsProperty = BindableProperty.Create(
        nameof(Items),
        typeof(IReadOnlyList<FolderSizeRow>),
        typeof(TreemapChart),
        null,
        propertyChanged: (bindable, _, _) => ((TreemapChart)bindable).Reset());

    public static readonly BindableProperty OpenCommandProperty = BindableProperty.Create(
        nameof(OpenCommand),
        typeof(ICommand),
        typeof(TreemapChart));

    private const int MaximumTiles = 120;
    private const int SeriesCount = 5;
    private const float GapPixels = 2;
    private const float CornerPixels = 4;

    private List<FolderSizeRow> _tiles = [];
    private SKRect[] _rects = [];

    public TreemapChart()
    {
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, e) =>
        {
            if (e.GetPosition(this) is Point point)
            {
                Open(HitTest(point));
            }
        };
        GestureRecognizers.Add(tap);
    }

    public IReadOnlyList<FolderSizeRow>? Items
    {
        get => (IReadOnlyList<FolderSizeRow>?)GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }

    public ICommand? OpenCommand
    {
        get => (ICommand?)GetValue(OpenCommandProperty);
        set => SetValue(OpenCommandProperty, value);
    }

    protected override void Draw(SKCanvas canvas, SKRect bounds)
    {
        _rects = TreemapLayout.Squarify([.. _tiles.Select(tile => tile.Share)], bounds);

        using SKPaint fill = new() { IsAntialias = true, Style = SKPaintStyle.Fill };
        using SKPaint text = new() { IsAntialias = true, Color = Resolve("Surface") };
        using SKFont nameFont = Font(12);
        using SKFont sizeFont = Font(11);

        float gap = GapPixels * Density / 2;
        float corner = CornerPixels * Density;
        float padding = 6 * Density;
        float alpha = (float)Reveal;

        for (int i = 0; i < _tiles.Count; i++)
        {
            SKRect tile = _rects[i];
            tile.Inflate(-gap, -gap);

            if (tile.Width <= 0 || tile.Height <= 0)
            {
                continue;
            }

            bool dimmed = Hovered >= 0 && Hovered != i;
            fill.Color = Resolve(ColorKey(i), alpha * (dimmed ? 0.45f : 1));
            canvas.DrawRoundRect(tile, corner, corner, fill);

            if (tile.Width < 56 * Density || tile.Height < 22 * Density)
            {
                continue;
            }

            float width = tile.Width - padding * 2;
            float baseline = tile.Top + padding + nameFont.Size;

            canvas.DrawText(Fit(_tiles[i].Name, nameFont, width), tile.Left + padding, baseline, SKTextAlign.Left, nameFont, text);

            if (tile.Height >= 40 * Density)
            {
                canvas.DrawText(
                    Fit(_tiles[i].Size, sizeFont, width),
                    tile.Left + padding,
                    baseline + sizeFont.Size + 3 * Density,
                    SKTextAlign.Left,
                    sizeFont,
                    text);
            }
        }
    }

    protected override int HitTest(Point point)
    {
        float x = (float)point.X * Density;
        float y = (float)point.Y * Density;

        for (int i = 0; i < _rects.Length && i < _tiles.Count; i++)
        {
            if (_rects[i].Contains(x, y))
            {
                return i;
            }
        }

        return -1;
    }

    protected override string Describe(int index)
    {
        if (index < 0 || index >= _tiles.Count)
        {
            return string.Empty;
        }

        FolderSizeRow tile = _tiles[index];

        return $"{tile.Name} · {tile.Size} · {tile.Share.ToString("P0", CultureInfo.CurrentCulture)}";
    }

    private void Reset()
    {
        _tiles = [.. (Items ?? []).Where(row => row.Share > 0).Take(MaximumTiles)];
        _rects = [];

        Replay();
    }

    private void Open(int index)
    {
        if (index < 0 || index >= _tiles.Count)
        {
            return;
        }

        FolderSizeRow tile = _tiles[index];

        if (tile.CanOpen && OpenCommand?.CanExecute(tile) == true)
        {
            OpenCommand.Execute(tile);
        }
    }

    private string ColorKey(int index) => _tiles[index].IsLooseFiles
        ? "TextFaint"
        : $"Series{index % SeriesCount + 1}";

    private static string Fit(string value, SKFont font, float width)
    {
        if (width <= 0)
        {
            return string.Empty;
        }

        if (font.MeasureText(value) <= width)
        {
            return value;
        }

        const string ellipsis = "…";

        for (int length = value.Length - 1; length > 0; length--)
        {
            string candidate = value[..length] + ellipsis;
            if (font.MeasureText(candidate) <= width)
            {
                return candidate;
            }
        }

        return string.Empty;
    }
}
