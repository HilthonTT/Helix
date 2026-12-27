using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Helix.Infrastructure.Database;

public static class DatabaseInitializer
{
    private const string BackupSuffix = ".bak";

    public static string Directory => DatabaseLocation.Directory;

    public static bool Exists() => File.Exists(DatabaseLocation.Path);

    public static bool HasPendingMigrations(AppDbContext context) =>
        context.Database.GetPendingMigrations().Any();

    public static void Initialize(AppDbContext context, ILogger logger)
    {
        string path = DatabaseLocation.Path;
        bool existed = File.Exists(path);

        logger.LogInformation(
            "Database at {Directory}: {State}.",
            DatabaseLocation.Directory,
            existed ? "found" : "not found, a new one will be created");

        if (existed)
        {
            BackUpDaily(context, path, logger);
            BackUpBeforeMigrating(context, path, logger);
        }

        context.Database.Migrate();
    }

    internal static void BackUpDaily(AppDbContext context, string path, ILogger logger)
    {
        try
        {
            DateTime utcNow = DateTime.UtcNow;

            if (!DatabaseBackups.IsDue(path, utcNow))
            {
                return;
            }

            string verdict = context.Database.SqlQueryRaw<string>("PRAGMA quick_check(1);").AsEnumerable().First();
            if (verdict != "ok")
            {
                logger.LogError("The database failed its integrity check, so the earlier backups were kept and none was made.");

                return;
            }

            context.Database.ExecuteSqlRaw("PRAGMA wal_checkpoint(TRUNCATE);");

            DatabaseBackups.Create(path, utcNow);

            logger.LogInformation("The database was backed up; the last {Count} daily copies are kept.", DatabaseBackups.Kept);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not make the daily copy of the database.");
        }
    }

    private static void BackUpBeforeMigrating(AppDbContext context, string path, ILogger logger)
    {
        try
        {
            string[] pending = [.. context.Database.GetPendingMigrations()];
            if (pending.Length == 0)
            {
                return;
            }

            string backupPath = path + BackupSuffix;

            context.Database.ExecuteSqlRaw("PRAGMA wal_checkpoint(TRUNCATE);");

            File.Copy(path, backupPath, overwrite: true);

            logger.LogInformation(
                "Applying {Count} migration(s); the database before them is kept at {Backup}.",
                pending.Length,
                Path.GetFileName(backupPath));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not back the database up before migrating it.");
        }
    }
}
