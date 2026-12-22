using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using NubArca.Api.Data;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace NubArca.Api.Tests.Integration;

// Proves `AddAlbumSectionsAndPartyPreSubmissions` as an UPGRADE of a real
// library and as a ROLLBACK of the application.
//
// The policy marks the migration compatible with the previous release, so
// that release, running on the migrated schema, must still delete albums the
// way it always has — items first, then the album row — even when an album
// has subalbums it knows nothing of. Down must also hand back the previous
// schema with every album membership intact.
//
// Own container, migrated to the migration immediately BEFORE the one under
// test, as the other migration tests do.
[Trait("Category", "External")]
[Collection("AlbumSectionRollbackMigration")]
public sealed class AlbumSectionRollbackMigrationTests : IAsyncLifetime
{
    private const string PreviousMigration = "20261208223822_AddLithophaneEngineVersions";
    private const string MigrationUnderTest = "20261214143712_AddAlbumSectionsAndPartyPreSubmissions";

    private PostgreSqlContainer? _container;
    private string? _connectionString;

    private bool Available => _connectionString is not null;

    public async Task InitializeAsync()
    {
        try
        {
            _container = new PostgreSqlBuilder()
                .WithImage("postgres:17-alpine")
                .WithDatabase("nubarca_sections")
                .WithUsername("nubarca")
                .WithPassword("nubarca")
                .Build();
            await _container.StartAsync();
            _connectionString = _container.GetConnectionString();
        }
        catch (Exception)
        {
            // No reachable Docker: the tests skip rather than fail.
            _connectionString = null;
        }
    }

    public async Task DisposeAsync()
    {
        if (_container is not null) await _container.DisposeAsync();
    }

    [SkippableFact]
    public async Task Upgrades_A_Library_And_Keeps_Every_Delete_Path_Of_The_Previous_Release()
    {
        Skip.IfNot(Available, "Docker is not available for the PostgreSQL integration container.");
        await using var ctx = CreateContext();
        var migrator = ctx.GetInfrastructure().GetRequiredService<IMigrator>();
        await migrator.MigrateAsync(PreviousMigration);

        // A library as the previous release left it: two albums sharing a photograph.
        var (owner, keep, drop, file) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await ExecAsync(
            """
            SET session_replication_role = replica;
            INSERT INTO albums ("Id", "OwnerUserId", "Name", "ShowOnTv", "Version", "SortOldestFirst", "PrintLogoOptional", "CreatedAt", "UpdatedAt")
            VALUES (@keep, @owner, 'Tenuto', false, 1, false, false, now(), now()),
                   (@drop, @owner, 'Eliminato', false, 1, false, false, now(), now());
            INSERT INTO album_items ("Id", "AlbumId", "FileItemId", "AddedAt", "AddedByUserId", "SortOrder", "PhotoTextVersion")
            VALUES (gen_random_uuid(), @keep, @file, now(), @owner, 0, 0),
                   (gen_random_uuid(), @drop, @file, now(), @owner, 0, 0);
            """,
            ("owner", owner), ("keep", keep), ("drop", drop), ("file", file));

        await migrator.MigrateAsync(MigrationUnderTest);
        Assert.Equal(2L, await ScalarAsync("SELECT count(*) FROM album_items WHERE \"SectionId\" IS NULL"));

        // Both albums get a subalbum holding the photograph, as the new release would.
        foreach (var album in new[] { keep, drop })
        {
            var section = Guid.NewGuid();
            await ExecAsync(
                """
                INSERT INTO album_sections ("Id", "AlbumId", "Name", "NameKey", "SortOrder", "CreatedAt", "UpdatedAt")
                VALUES (@section, @album, 'Natale', 'NATALE', 1, now(), now());
                UPDATE album_items SET "SectionId" = @section WHERE "AlbumId" = @album;
                """,
                ("section", section), ("album", album));
        }

        // The previous release deletes an album: its items, then the album row.
        await ExecAsync(
            """
            DELETE FROM album_items WHERE "AlbumId" = @drop;
            DELETE FROM albums WHERE "Id" = @drop;
            """,
            ("drop", drop));
        Assert.Equal(0L, await ScalarAsync($"SELECT count(*) FROM album_sections WHERE \"AlbumId\" = '{drop}'"));
        // ...and removes one photograph from an album, which knows nothing of subalbums either.
        await ExecAsync("DELETE FROM album_items WHERE \"AlbumId\" = @keep AND \"FileItemId\" = @file",
            ("keep", keep), ("file", file));
        await ExecAsync(
            """
            SET session_replication_role = replica;
            INSERT INTO album_items ("Id", "AlbumId", "FileItemId", "AddedAt", "AddedByUserId", "SortOrder", "PhotoTextVersion")
            VALUES (gen_random_uuid(), @keep, @file, now(), @owner, 0, 0);
            """,
            ("keep", keep), ("file", file), ("owner", owner));

        // Down returns the previous schema with the membership intact, and Up again works.
        await migrator.MigrateAsync(PreviousMigration);
        Assert.Equal(0L, await ScalarAsync(
            "SELECT count(*) FROM information_schema.tables WHERE table_name = 'album_sections'"));
        Assert.Equal(1L, await ScalarAsync($"SELECT count(*) FROM album_items WHERE \"AlbumId\" = '{keep}'"));
        await migrator.MigrateAsync(MigrationUnderTest);
        Assert.Equal(1L, await ScalarAsync($"SELECT count(*) FROM album_items WHERE \"AlbumId\" = '{keep}'"));
    }

    private AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_connectionString).Options);

    private async Task ExecAsync(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
        await command.ExecuteNonQueryAsync();
    }

    private async Task<object?> ScalarAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        var value = await command.ExecuteScalarAsync();
        return value is DBNull ? null : value is int i ? (long)i : value;
    }
}
