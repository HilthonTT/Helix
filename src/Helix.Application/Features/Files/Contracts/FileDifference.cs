namespace Helix.Application.Features.Files.Contracts;

public sealed record FileDifference(
    string RelativePath,
    long? SourceLength,
    long? DestinationLength,
    DateTime? SourceLastWriteUtc,
    DateTime? DestinationLastWriteUtc);
