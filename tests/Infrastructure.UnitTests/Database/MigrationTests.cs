using FluentAssertions;
using Helix.Infrastructure.Database;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Infrastructure.UnitTests.Database;

public sealed class MigrationTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public MigrationTests()
    {
        _connection.Open();
    }

    public void Dispose() => _connection.Dispose();

    private AppDbContext CreateContext() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseSqlite(_connection)
        .Options);

    [Fact]
    public void Migrations_Should_CreateATableForEveryEntity()
    {
        using AppDbContext context = CreateContext();

        context.Database.Migrate();

        List<string> tables = [];
        using (SqliteCommand command = _connection.CreateCommand())
        {
            command.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table'";

            using SqliteDataReader reader = command.ExecuteReader();
            while (reader.Read())
            {
                tables.Add(reader.GetString(0));
            }
        }

        IEnumerable<string?> expected = context.Model.GetEntityTypes()
            .Where(entity => entity.GetTableName() is not null)
            .Select(entity => entity.GetTableName());

        tables.Should().Contain(expected);
    }

    [Fact]
    public void Model_Should_HaveNoChangesMissingFromAMigration()
    {
        using AppDbContext context = CreateContext();

        context.Database.HasPendingModelChanges().Should().BeFalse(
            "a model change needs a migration that carries it, not an empty one");
    }
}
