using Microsoft.EntityFrameworkCore;
using Npgsql;
using NubArca.Api.Albums;
using NubArca.Api.Albums.Sharing;
using NubArca.Api.Data;
using NubArca.Api.Domain;
using NubArca.Api.Tests.Integration;
using Xunit;

namespace NubArca.Api.Tests.Albums;

/// <summary>
/// Subalbum writes racing each other, on real PostgreSQL.
///
/// Every write to an album's subalbums takes the album's row lock first, and
/// the database backs the two rules that matter on its own: one case-folded
/// name per album, and a membership that can only name a subalbum of its own
/// album. SQLite serializes every writer through one connection, so none of
/// this can be shown there.
/// </summary>
[Collection(PostgresIntegrationCollection.Name)]
[Trait("Category", "External")]
public sealed class AlbumSectionRacePostgresTests : IAsyncLifetime
{
    private readonly PostgresContainerFixture _fixture;
    private DbContextOptions<AppDbContext>? _options;

    private readonly Guid _ownerId = Guid.NewGuid();
    private readonly Guid _albumId = Guid.NewGuid();
    private readonly Guid _otherAlbumId = Guid.NewGuid();
    private readonly List<Guid> _files = [];

    public AlbumSectionRacePostgresTests(PostgresContainerFixture fixture) => _fixture = fixture;

    public async Task InitializeAsync()
    {
        if (!_fixture.Available) return;
        _options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_fixture.ConnectionString!).Options;
        await _fixture.ResetDatabaseAsync();

        var now = DateTime.UtcNow;
        await using var db = NewContext();
        db.Users.Add(new User { Id = _ownerId, Email = $"o-{_ownerId:N}@example.com", DisplayName = "O", CreatedAt = now });
        foreach (var id in new[] { _albumId, _otherAlbumId })
        {
            db.Albums.Add(new Album { Id = id, OwnerUserId = _ownerId, Name = $"A {id:N}", CreatedAt = now, UpdatedAt = now });
        }
        var blob = Guid.NewGuid();
        db.BlobObjects.Add(new BlobObject
        {
            Id = blob, Sha256 = new string('e', 64), SizeBytes = 1, StorageKey = "objects/ee/ee/t",
            ReferenceCount = 1, CreatedAt = now,
        });
        for (var i = 0; i < 20; i++)
        {
            var file = Guid.NewGuid();
            _files.Add(file);
            db.FileItems.Add(new FileItem
            {
                Id = file, OwnerUserId = _ownerId, BlobObjectId = blob, Name = $"p{i}.jpg", MimeType = "image/jpeg",
                SizeBytes = 1, Width = 10, Height = 10, CreatedAt = now, EffectiveDateTaken = now,
            });
            db.AlbumItems.Add(new AlbumItem
            {
                Id = Guid.NewGuid(), AlbumId = _albumId, FileItemId = file, SortOrder = i, AddedAt = now,
                AddedByUserId = _ownerId,
            });
        }
        await db.SaveChangesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [SkippableFact]
    public async Task Two_Creates_Differing_Only_In_Case_Leave_One_Subalbum()
    {
        Skip.IfNot(_fixture.Available, "Docker is not available; integration test skipped.");
        for (var round = 0; round < 6; round++)
        {
            var name = $"Natale {round}";
            var results = await TogetherAsync(
                s => s.CreateAsync(_albumId, _ownerId, name),
                s => s.CreateAsync(_albumId, _ownerId, name.ToUpperInvariant()));
            Assert.Single(results, r => r.Outcome == AlbumSectionOutcome.Ok);
            Assert.Single(results, r => r.Outcome == AlbumSectionOutcome.DuplicateName);
        }
        await using var db = NewContext();
        Assert.Equal(6, await db.AlbumSections.CountAsync(s => s.AlbumId == _albumId));
    }

    [SkippableFact]
    public async Task Creates_Racing_For_The_Last_Place_Respect_The_Limit()
    {
        Skip.IfNot(_fixture.Available, "Docker is not available; integration test skipped.");
        await using (var db = NewContext())
        {
            var now = DateTime.UtcNow;
            for (var i = 0; i < AlbumSectionLimits.MaxSectionsPerAlbum - 1; i++)
            {
                db.AlbumSections.Add(new AlbumSection
                {
                    Id = Guid.NewGuid(), AlbumId = _albumId, Name = $"S{i}", NameKey = $"S{i}", SortOrder = i,
                    CreatedAt = now, UpdatedAt = now,
                });
            }
            await db.SaveChangesAsync();
        }

        var results = await TogetherAsync(Enumerable.Range(0, 6)
            .Select(i => (Func<IAlbumSectionService, Task<AlbumSectionResult<AlbumSectionDto>>>)
                (s => s.CreateAsync(_albumId, _ownerId, $"Ultimo {i}")))
            .ToArray());
        Assert.Single(results, r => r.Outcome == AlbumSectionOutcome.Ok);
        Assert.Equal(5, results.Count(r => r.Outcome == AlbumSectionOutcome.TooMany));

        // The product's own subalbum does not use the host's places, so it
        // still fits in a full album.
        await using var check = NewContext();
        var system = await AlbumSectionService.EnsureSystemSectionAsync(
            check, _albumId, AlbumSectionSystemKeys.PartyPreSubmissions, "Inviate prima", DateTime.UtcNow, default);
        Assert.NotNull(system);
        Assert.Equal(AlbumSectionLimits.MaxSectionsPerAlbum + 1,
            await check.AlbumSections.CountAsync(s => s.AlbumId == _albumId));
    }

    [SkippableFact]
    public async Task A_Move_Racing_A_Delete_Never_Fails_And_Never_Points_At_Nothing()
    {
        Skip.IfNot(_fixture.Available, "Docker is not available; integration test skipped.");
        for (var round = 0; round < 8; round++)
        {
            Guid target;
            await using (var db = NewContext())
            {
                var created = await Service(db).CreateAsync(_albumId, _ownerId, $"Gita {round}");
                target = created.Value!.Id;
            }

            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            await using var moverDb = NewContext();
            await using var deleterDb = NewContext();
            var move = Task.Run(async () =>
            {
                await gate.Task;
                return await Service(moverDb).AssignAsync(_albumId, _ownerId, target, _files);
            });
            var delete = Task.Run(async () =>
            {
                await gate.Task;
                return await Service(deleterDb).DeleteAsync(_albumId, target, _ownerId);
            });
            gate.SetResult();
            var (moved, deleted) = (await move, await delete);

            Assert.Equal(AlbumSectionOutcome.Ok, deleted.Outcome);
            Assert.True(moved.Outcome is AlbumSectionOutcome.Ok or AlbumSectionOutcome.NotFound, $"round {round}: {moved.Outcome}");
            await using var check = NewContext();
            Assert.False(await check.AlbumItems.AnyAsync(ai => ai.SectionId == target));
        }
    }

    [SkippableFact]
    public async Task The_Products_Subalbum_Racing_A_Hosts_Of_The_Same_Name_Never_Fails()
    {
        Skip.IfNot(_fixture.Available, "Docker is not available; integration test skipped.");
        await using var a = NewContext();
        await using var b = NewContext();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var system = Task.Run(async () =>
        {
            await gate.Task;
            return await AlbumSectionService.EnsureSystemSectionAsync(
                a, _albumId, AlbumSectionSystemKeys.PartyPreSubmissions, "Inviate prima", DateTime.UtcNow, default);
        });
        var host = Task.Run(async () =>
        {
            await gate.Task;
            return await Service(b).CreateAsync(_albumId, _ownerId, "inviate PRIMA");
        });
        gate.SetResult();
        // The product's always gets made: numbered when the host's came first.
        // The host's is refused as a duplicate only when the product's came first.
        Assert.NotNull(await system);
        var hostOutcome = (await host).Outcome;
        Assert.True(hostOutcome is AlbumSectionOutcome.Ok or AlbumSectionOutcome.DuplicateName, hostOutcome.ToString());

        await using var check = NewContext();
        var names = await check.AlbumSections.Where(s => s.AlbumId == _albumId).Select(s => s.NameKey).ToListAsync();
        Assert.Equal(hostOutcome == AlbumSectionOutcome.Ok ? 2 : 1, names.Count);
        Assert.Equal(names.Count, names.Distinct().Count());
    }

    [SkippableFact]
    public async Task The_Database_Refuses_A_Membership_In_Another_Albums_Subalbum()
    {
        Skip.IfNot(_fixture.Available, "Docker is not available; integration test skipped.");
        await using var db = NewContext();
        var foreign = (await Service(db).CreateAsync(_otherAlbumId, _ownerId, "Altrove")).Value!.Id;
        var error = await Assert.ThrowsAsync<PostgresException>(() => db.AlbumItems
            .Where(ai => ai.AlbumId == _albumId && ai.FileItemId == _files[0])
            .ExecuteUpdateAsync(u => u.SetProperty(ai => ai.SectionId, foreign)));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, error.SqlState);
    }

    [SkippableFact]
    public async Task An_Album_With_Subalbums_Is_Deleted_The_Way_The_Previous_Release_Deletes_It()
    {
        Skip.IfNot(_fixture.Available, "Docker is not available; integration test skipped.");
        await using var db = NewContext();
        var section = (await Service(db).CreateAsync(_albumId, _ownerId, "Natale")).Value!.Id;
        await Service(db).AssignAsync(_albumId, _ownerId, section, _files.Take(5).ToList());

        // 0.4.26 knows nothing of subalbums: it deletes the album's items, then the album.
        await db.Database.ExecuteSqlRawAsync("DELETE FROM album_items WHERE \"AlbumId\" = {0}", _albumId);
        await db.Database.ExecuteSqlRawAsync("DELETE FROM albums WHERE \"Id\" = {0}", _albumId);
        Assert.False(await db.AlbumSections.AnyAsync(s => s.AlbumId == _albumId));
    }

    // --- helpers -----------------------------------------------------------

    private async Task<T[]> TogetherAsync<T>(params Func<IAlbumSectionService, Task<T>>[] calls)
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var contexts = calls.Select(_ => NewContext()).ToList();
        try
        {
            var tasks = calls.Select((call, i) => Task.Run(async () =>
            {
                await gate.Task;
                return await call(Service(contexts[i]));
            })).ToArray();
            gate.SetResult();
            return await Task.WhenAll(tasks);
        }
        finally
        {
            foreach (var c in contexts) await c.DisposeAsync();
        }
    }

    private static AlbumSectionService Service(AppDbContext db) =>
        new(db, new AlbumAccessResolver(db), TimeProvider.System);

    private AppDbContext NewContext() => new(_options!);
}
