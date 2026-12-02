namespace Helix.Application.Abstractions.Files;

public sealed record FileListing(IReadOnlyList<FileEntry> Files, int Unreadable)
{
    public static readonly FileListing Empty = new([], 0);

    public long TotalBytes => Files.Sum(file => file.Length);
}
