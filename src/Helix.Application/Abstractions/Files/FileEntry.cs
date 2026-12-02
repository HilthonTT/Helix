namespace Helix.Application.Abstractions.Files;

public sealed record FileEntry(string RelativePath, long Length, DateTime LastWriteUtc);
