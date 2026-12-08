namespace Helix.App.Models;

public sealed record LegendRowDisplay(string ColorKey, string Label, string Value, string Detail = "")
{
    public bool HasDetail => Detail.Length > 0;
}
