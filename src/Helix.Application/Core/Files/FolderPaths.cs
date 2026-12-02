using Helix.Application.Core.Errors;

namespace Helix.Application.Core.Files;

public static class FolderPaths
{
    public static Result<string> Normalize(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return Result.Failure<string>(FileErrors.PathRequired);
        }

        string trimmed = path.Trim();

        if (trimmed.Length == 2 && trimmed[1] == ':' && char.IsAsciiLetter(trimmed[0]))
        {
            trimmed += Path.DirectorySeparatorChar;
        }

        try
        {
            if (!Path.IsPathFullyQualified(trimmed))
            {
                return Result.Failure<string>(FileErrors.PathInvalid);
            }

            string full = Path.GetFullPath(trimmed);
            string root = Path.GetPathRoot(full) ?? string.Empty;

            return full.Length > root.Length ? Path.TrimEndingDirectorySeparator(full) : full;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return Result.Failure<string>(FileErrors.PathInvalid);
        }
    }

    public static bool IsInside(string path, string root, StringComparison comparison)
    {
        if (string.Equals(path, root, comparison))
        {
            return true;
        }

        string prefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;

        return path.StartsWith(prefix, comparison);
    }

    public static bool AreSameOrNested(string first, string second, StringComparison comparison) =>
        IsInside(first, second, comparison) || IsInside(second, first, comparison);

    public static IEnumerable<string> ParentsOf(string relativePath)
    {
        string? parent = Path.GetDirectoryName(relativePath);

        while (!string.IsNullOrEmpty(parent))
        {
            yield return parent;

            parent = Path.GetDirectoryName(parent);
        }
    }
}
