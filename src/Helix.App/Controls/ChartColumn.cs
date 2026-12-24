namespace Helix.App.Controls;

public sealed record ChartColumn(string Label, IReadOnlyList<double> Values, string Tooltip = "")
{
    public double Total => Values.Sum();

    public bool Equals(ChartColumn? other) =>
        other is not null &&
        Label == other.Label &&
        Tooltip == other.Tooltip &&
        Values.SequenceEqual(other.Values);

    public override int GetHashCode() => HashCode.Combine(Label, Tooltip, Values.Count);
}
