using SkiaSharp;

namespace Helix.App.Controls;

internal static class TreemapLayout
{
    public static SKRect[] Squarify(IReadOnlyList<double> values, SKRect bounds)
    {
        var rects = new SKRect[values.Count];

        double total = values.Sum(value => Math.Max(0, value));
        if (total <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
        {
            return rects;
        }

        double scale = bounds.Width * (double)bounds.Height / total;
        SKRect free = bounds;
        int start = 0;

        while (start < values.Count)
        {
            double side = Math.Min(free.Width, free.Height);
            double rowArea = 0;
            double worst = double.MaxValue;
            int end = start;

            while (end < values.Count)
            {
                double nextArea = rowArea + Area(values[end], scale);
                double nextWorst = Worst(values, start, end + 1, nextArea, side, scale);

                if (end > start && nextWorst > worst)
                {
                    break;
                }

                rowArea = nextArea;
                worst = nextWorst;
                end++;
            }

            free = Place(values, start, end, rowArea, free, scale, rects, last: end == values.Count);
            start = end;
        }

        return rects;
    }

    private static double Area(double value, double scale) => Math.Max(0, value) * scale;

    private static double Worst(IReadOnlyList<double> values, int start, int end, double rowArea, double side, double scale)
    {
        if (rowArea <= 0 || side <= 0)
        {
            return double.MaxValue;
        }

        double sideSquared = side * side;
        double rowSquared = rowArea * rowArea;
        double worst = 0;

        for (int i = start; i < end; i++)
        {
            double area = Area(values[i], scale);
            if (area <= 0)
            {
                continue;
            }

            worst = Math.Max(worst, Math.Max(sideSquared * area / rowSquared, rowSquared / (sideSquared * area)));
        }

        return worst;
    }

    private static SKRect Place(
        IReadOnlyList<double> values,
        int start,
        int end,
        double rowArea,
        SKRect free,
        double scale,
        SKRect[] rects,
        bool last)
    {
        bool column = free.Width >= free.Height;
        double length = column ? free.Height : free.Width;
        float thickness = last || rowArea <= 0 || length <= 0
            ? (column ? free.Width : free.Height)
            : (float)Math.Min(rowArea / length, column ? free.Width : free.Height);

        float cursor = column ? free.Top : free.Left;

        for (int i = start; i < end; i++)
        {
            float extent = rowArea <= 0 ? 0 : (float)(Area(values[i], scale) / rowArea * length);
            if (i == end - 1)
            {
                extent = (column ? free.Bottom : free.Right) - cursor;
            }

            rects[i] = column
                ? new SKRect(free.Left, cursor, free.Left + thickness, cursor + extent)
                : new SKRect(cursor, free.Top, cursor + extent, free.Top + thickness);

            cursor += extent;
        }

        return column
            ? new SKRect(free.Left + thickness, free.Top, free.Right, free.Bottom)
            : new SKRect(free.Left, free.Top + thickness, free.Right, free.Bottom);
    }
}
