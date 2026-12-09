using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using NubArca.Api.Data;
using NubArca.Api.Domain;
using NubArca.Api.Lithophanes;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace NubArca.Api.Tests.Integration;

// Lithophane engine numbers on a real PostgreSQL that already holds projects:
// every existing project, map and strip stays the legacy engine (never claimed
// to be a newer one), a published STL is untouched, a strip an older
// application inserts is recognised as legacy, and a strip is only ever
// recorded onto the map and engine it was drawn for.
[Trait("Category", "External")]
[Collection("LithophaneEngineMigration")]
public sealed class LithophaneEngineMigrationTests : IAsyncLifetime
{
    private const string PreviousMigration = "20261125130000_AddSubjectCutoutQueue";
    private const string MigrationUnderTest = "20261208223822_AddLithophaneEngineVersions";

    private PostgreSqlContainer? _container;
    private string? _connectionString;
    private bool Available => _connectionString is not null;
    private readonly Guid _owner = Guid.NewGuid();
    private readonly Guid _ready = Guid.NewGuid();
    private readonly Guid _running = Guid.NewGuid();

    public async Task InitializeAsync()
    {
        try
        {
            _container = new PostgreSqlBuilder().WithImage("postgres:17-alpine")
                .WithDatabase("nubarca_lithophane_engine").WithUsername("nubarca").WithPassword("nubarca").Build();
            await _container.StartAsync();
            _connectionString = _container.GetConnectionString();
        }
        catch (Exception)
        {
            _connectionString = null; // No reachable Docker: the tests skip rather than fail.
        }
    }

    public async Task DisposeAsync()
    {
        if (_container is not null) await _container.DisposeAsync();
    }

    [Fact]
    public async Task Existing_projects_stay_legacy_and_new_strips_only_join_their_own_engine()
    {
        Skip.IfNot(Available, "Docker is not available for the PostgreSQL integration container.");
        await MigrateAsync(PreviousMigration);
        await SeedAsync();

        await MigrateAsync(MigrationUnderTest);

        Assert.Equal(1, await ScalarAsync<int>(@"SELECT ""EngineVersion"" FROM lithophane_projects WHERE ""Id"" = @p", ("p", _ready)));
        Assert.Equal(1, await ScalarAsync<int>(@"SELECT ""PixelMapEngineVersion"" FROM lithophane_projects WHERE ""Id"" = @p", ("p", _running)));
        Assert.Equal(1, await ScalarAsync<int>(@"SELECT ""EngineVersion"" FROM lithophane_strips WHERE ""ProjectId"" = @p", ("p", _running)));
        Assert.Equal("objects/st/l0/ready-stl", await ScalarAsync<string>(
            @"SELECT ""ArtifactStorageKey"" FROM lithophane_projects WHERE ""Id"" = @p", ("p", _ready)));
        Assert.Equal(0, await ScalarAsync<long>(
            @"SELECT count(*) FROM lithophane_projects WHERE ""ArtifactSizeBytes"" IS NOT NULL OR ""ArtifactTriangleCount"" IS NOT NULL"));

        // An application that predates engine numbers inserts without the
        // column: the default marks its strip legacy.
        await ExecuteAsync(@"INSERT INTO lithophane_strips (""ProjectId"", ""FirstRow"", ""EndRow"", ""StorageKey"")
            VALUES (@p, 16, 32, 'objects/st/r1/old')", ("p", _running));
        Assert.Equal(1, await ScalarAsync<int>(
            @"SELECT ""EngineVersion"" FROM lithophane_strips WHERE ""ProjectId"" = @p AND ""FirstRow"" = 16", ("p", _running)));

        await using var ctx = CreateContext();
        // A current strip onto a legacy project: refused.
        var strip = new LithophaneStrip { ProjectId = _running, FirstRow = 32, EndRow = 48, StorageKey = "objects/st/r2/new",
            EngineVersion = LithophaneEngine.Current };
        Assert.Equal(0, await LithophaneService.InsertStripAsync(ctx, strip, "objects/ma/p0/map", default));
        // After the move to this engine: accepted onto the same map, refused onto another one.
        await ExecuteAsync(@"UPDATE lithophane_projects SET ""EngineVersion"" = @e WHERE ""Id"" = @p",
            ("e", LithophaneEngine.Current), ("p", _running));
        Assert.Equal(0, await LithophaneService.InsertStripAsync(ctx, strip, "objects/ma/p1/other", default));
        Assert.Equal(1, await LithophaneService.InsertStripAsync(ctx, strip, "objects/ma/p0/map", default));
        // A repeated insert by an overlapping worker is a no-op, not an error.
        Assert.Equal(0, await LithophaneService.InsertStripAsync(ctx, strip, "objects/ma/p0/map", default));
        // A published project takes no strip at all.
        Assert.Equal(0, await LithophaneService.InsertStripAsync(ctx,
            new LithophaneStrip { ProjectId = _ready, FirstRow = 0, EndRow = 16, StorageKey = "objects/st/r3/x",
                EngineVersion = LithophaneEngine.Legacy }, "objects/ma/p2/ready-map", default));
    }

    private async Task SeedAsync()
    {
        await ExecuteAsync(@"INSERT INTO access_roles (""Key"", ""Name"", ""Description"", ""IsSystem"", ""IsAdministrator"",
            ""Version"", ""CreatedAt"", ""UpdatedAt"") VALUES ('member', 'Member', 'Test role', true, false, 1, now(), now())
            ON CONFLICT (""Key"") DO NOTHING");
        await ExecuteAsync(@"INSERT INTO users (""Id"", ""Email"", ""DisplayName"", ""FirstName"", ""LastName"", ""PasswordHash"",
            ""RoleKey"", ""SecurityVersion"", ""TimeZone"", ""UiLanguage"", ""CreatedAt"")
            VALUES (@o, @mail, 'Owner', 'Owner', 'Test', '', 'member', 1, 'UTC', 'it', now())",
            ("o", _owner), ("mail", $"owner-{_owner:N}@example.invalid"));
        foreach (var (id, map, stl) in new[]
                 {
                     (_ready, "objects/ma/p2/ready-map", (string?)"objects/st/l0/ready-stl"),
                     (_running, "objects/ma/p0/map", (string?)null),
                 })
        {
            await ExecuteAsync(@"INSERT INTO lithophane_projects (""Id"", ""OwnerUserId"", ""RequestId"", ""SourceFileItemId"",
                ""JobId"", ""Name"", ""SettingsJson"", ""EngineVersion"", ""PixelMapStorageKey"", ""ArtifactStorageKey"", ""CreatedAt"")
                VALUES (@id, @o, @r, @s, @j, 'Sfera', '{}', 1, @map, @stl, now())",
                ("id", id), ("o", _owner), ("r", Guid.NewGuid()), ("s", Guid.Empty), ("j", Guid.NewGuid()),
                ("map", map), ("stl", (object?)stl ?? DBNull.Value));
        }
        await ExecuteAsync(@"INSERT INTO lithophane_strips (""ProjectId"", ""FirstRow"", ""EndRow"", ""StorageKey"")
            VALUES (@p, 0, 16, 'objects/st/r0/strip')", ("p", _running));
    }

    private async Task MigrateAsync(string target)
    {
        await using var ctx = CreateContext();
        await ctx.GetInfrastructure().GetRequiredService<IMigrator>().MigrateAsync(target);
    }

    private AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_connectionString!).Options);

    private async Task<T> ScalarAsync<T>(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
        return (T)Convert.ChangeType((await command.ExecuteScalarAsync())!, typeof(T));
    }

    private async Task ExecuteAsync(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
        await command.ExecuteNonQueryAsync();
    }
}
