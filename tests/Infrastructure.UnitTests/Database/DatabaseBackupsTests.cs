using FluentAssertions;
using Helix.Infrastructure.Database;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Infrastructure.UnitTests.Database;

public sealed class DatabaseBackupsTests : IDisposable
{
    private static readonly DateTime Today = new(2026, 12, 21, 9, 0, 0, DateTimeKind.Utc);

    private readonly string _directory = Directory.CreateTempSubdirectory("helix-backups").FullName;
    private readonly string _path;
    private readonly string _backups;

    public DatabaseBackupsTests()
    {
        _path = Path.Combine(_directory, "helix.db");
        _backups = Path.Combine(_directory, DatabaseBackups.FolderName);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public void Create_Should_KeepOneCopyPerDay_AndDropTheOldest()
    {
        for (int day = 0; day < DatabaseBackups.Kept + 2; day++)
        {
            File.WriteAllText(_path, $"day {day}");

            DatabaseBackups.IsDue(_path, Today.AddDays(day)).Should().BeTrue();
            DatabaseBackups.Create(_path, Today.AddDays(day));
            DatabaseBackups.IsDue(_path, Today.AddDays(day).AddHours(5)).Should().BeFalse();
        }

        string[] kept = [.. Directory.GetFiles(_backups).Order(StringComparer.Ordinal)];

        kept.Should().HaveCount(DatabaseBackups.Kept);
        File.ReadAllText(kept[0]).Should().Be("day 2");
        File.ReadAllText(kept[^1]).Should().Be($"day {DatabaseBackups.Kept + 1}");
    }

    [Fact]
    public void IsDue_Should_BeFalse_WithoutADatabase()
    {
        DatabaseBackups.IsDue(_path, Today).Should().BeFalse();
    }

    [Fact]
    public void BackUpDaily_Should_CopyADatabaseThatOpens()
    {
        using (AppDbContext context = CreateContext())
        {
            context.Database.Migrate();
            DatabaseInitializer.BackUpDaily(context, _path, NullLogger.Instance);
        }

        string backup = Directory.GetFiles(_backups).Should().ContainSingle().Subject;

        using var connection = new SqliteConnection($"DataSource={backup}");
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE name = 'Drives'";
        command.ExecuteScalar().Should().Be(1L);
    }

    [Fact]
    public void BackUpDaily_Should_CopyNothing_WhenTheDatabaseCannotBeRead()
    {
        File.WriteAllText(_path, new string('x', 8192));

        using AppDbContext context = CreateContext();

        DatabaseInitializer.BackUpDaily(context, _path, NullLogger.Instance);

        Directory.Exists(_backups).Should().BeFalse();
    }

    private AppDbContext CreateContext() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseSqlite($"DataSource={_path}")
        .Options);
}
