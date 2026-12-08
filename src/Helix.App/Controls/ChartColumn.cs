namespace Helix.App.Controls;

public sealed record ChartColumn(string Label, IReadOnlyList<double> Values, string Tooltip = "")
{
    public double Total => Values.Sum();
}
