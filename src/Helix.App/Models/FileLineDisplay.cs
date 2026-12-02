namespace Helix.App.Models;

public sealed record FileLineDisplay(string Glyph, string Path, string Detail, bool IsRemoval)
{
    public bool HasDetail => Detail.Length > 0;
}
