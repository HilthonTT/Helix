namespace Helix.Application.Features.Files.Contracts;

public sealed record DuplicateRemoval(string KeepPath, IReadOnlyList<string> DeletePaths);
