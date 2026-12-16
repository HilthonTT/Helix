using Helix.Application.Abstractions.Files;
using Helix.Application.Features.Files.Contracts;

namespace Helix.Application.Core.Files;

public static class FolderTree
{
    private static readonly char[] Separators = [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar];

    public static FolderNode Build(string rootPath, FileListing listing, StringComparison comparison)
    {
        StringComparer comparer = StringComparer.FromComparison(comparison);

        var root = new FolderNode(NameOf(rootPath), rootPath);
        Dictionary<string, FolderNode> folders = new(comparer) { [string.Empty] = root };

        foreach (FileEntry file in listing.Files)
        {
            string[] parts = file.RelativePath.Split(Separators, StringSplitOptions.RemoveEmptyEntries);

            FolderNode parent = root;
            string key = string.Empty;

            for (int index = 0; index < parts.Length - 1; index++)
            {
                key = key.Length == 0 ? parts[index] : key + Path.DirectorySeparatorChar + parts[index];

                if (!folders.TryGetValue(key, out FolderNode? folder))
                {
                    folder = new FolderNode(parts[index], Path.Combine(rootPath, key));
                    folders[key] = folder;
                    parent.AddChild(folder);
                }

                parent = folder;
            }

            parent.AddOwnFile(file.Length);
        }

        root.Total();

        return root;
    }

    private static string NameOf(string path)
    {
        string name = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));

        return name.Length == 0 ? path : name;
    }
}
