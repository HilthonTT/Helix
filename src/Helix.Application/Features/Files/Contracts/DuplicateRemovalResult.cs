namespace Helix.Application.Features.Files.Contracts;

public sealed record DuplicateRemovalResult(int Deleted, long FreedBytes, int Changed, int Failed);
