namespace Helix.Application.Features.Files.Contracts;

public sealed class FolderNode(string name, string path)
{
    private readonly List<FolderNode> _children = [];

    public string Name { get; } = name;

    public string Path { get; } = path;

    public long Bytes { get; private set; }

    public int Files { get; private set; }

    public long OwnBytes { get; private set; }

    public int OwnFiles { get; private set; }

    public IReadOnlyList<FolderNode> Children => _children;

    internal void AddChild(FolderNode child) => _children.Add(child);

    internal void AddOwnFile(long length)
    {
        OwnBytes += length;
        OwnFiles++;
    }

    internal void Total()
    {
        foreach (FolderNode child in _children)
        {
            child.Total();
        }

        _children.Sort((first, second) => second.Bytes.CompareTo(first.Bytes));

        Bytes = OwnBytes + _children.Sum(child => child.Bytes);
        Files = OwnFiles + _children.Sum(child => child.Files);
    }
}
