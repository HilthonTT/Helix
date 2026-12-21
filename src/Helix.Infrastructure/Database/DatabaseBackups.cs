using System.Globalization;

namespace Helix.Infrastructure.Database;

internal static class DatabaseBackups
{
    public const int Kept = 7;

    public const string FolderName = "Backups";

    private const string Prefix = "helix-";

    private const string Extension = ".db";

    private const string PartialExtension = ".partial";

    public static bool IsDue(string databasePath, DateTime utcNow) =>
        File.Exists(databasePath) && !File.Exists(PathFor(databasePath, utcNow));

    public static void Create(string databasePath, DateTime utcNow)
    {
        string backup = PathFor(databasePath, utcNow);
        string folder = Path.GetDirectoryName(backup)!;

        Directory.CreateDirectory(folder);

        string partial = backup + PartialExtension;

        File.Copy(databasePath, partial, overwrite: true);
        File.Move(partial, backup, overwrite: true);

        List<string> expired = [.. Directory
            .EnumerateFiles(folder, $"{Prefix}*{Extension}")
            .OrderDescending(StringComparer.Ordinal)
            .Skip(Kept)];

        foreach (string path in expired)
        {
            File.Delete(path);
        }
    }

    private static string PathFor(string databasePath, DateTime utcNow) => Path.Combine(
        Path.GetDirectoryName(databasePath)!,
        FolderName,
        Prefix + utcNow.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + Extension);
}
