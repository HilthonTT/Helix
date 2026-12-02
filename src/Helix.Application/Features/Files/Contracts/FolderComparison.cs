namespace Helix.Application.Features.Files.Contracts;

public sealed record FolderComparison(
    IReadOnlyList<FileDifference> OnlyInSource,
    IReadOnlyList<FileDifference> OnlyInDestination,
    IReadOnlyList<FileDifference> Different,
    int Identical,
    int SourceUnreadable,
    int DestinationUnreadable)
{
    public bool IsInSync => OnlyInSource.Count == 0 && OnlyInDestination.Count == 0 && Different.Count == 0;
}
