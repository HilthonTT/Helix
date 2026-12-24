namespace Helix.App.Models;

public sealed record LegendRowDisplay(string ColorKey, string Label, string Value, string Detail = "", double? Fraction = null)
{
    public bool HasDetail => Detail.Length > 0;

    public bool HasBar => Fraction is not null;

    public double Bar => Fraction ?? 0;
}
