namespace Helix.Application.Features.Files.Contracts;

public sealed record DuplicateSet(string Hash, long Length, IReadOnlyList<string> Paths)
{
    public long WastedBytes => Length * (Paths.Count - 1);
}
