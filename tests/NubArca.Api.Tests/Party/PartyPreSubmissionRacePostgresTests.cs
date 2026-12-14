using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NubArca.Api.Data;
using NubArca.Api.Domain;
using NubArca.Api.Party;
using NubArca.Api.Tests.Integration;
using Xunit;

namespace NubArca.Api.Tests.Party;

/// <summary>
/// The pre-party upload budget, on real PostgreSQL.
///
/// What is under test is the point of acceptance: the budget is claimed INSIDE
/// the upload's own transaction, after the party link's row lock, against the
/// door as it stands at that moment. So the last slot is taken once, a budget
/// lowered or a link revoked or a party started during a batch stops it there,
/// a host change waits for the file being admitted, and a failure or a
/// cancellation between the claim and the commit consumes nothing.
///
/// The upload itself is a stand-in that keeps the real service's shape (one
/// transaction: admit, then the moderation row, then commit) without storing
/// bytes, so each race can be held open at the exact step it is about.
/// </summary>
[Collection(PostgresIntegrationCollection.Name)]
[Trait("Category", "External")]
public sealed class PartyPreSubmissionRacePostgresTests : IAsyncLifetime
{
    private readonly PostgresContainerFixture _fixture;
    private DbContextOptions<AppDbContext>? _options;

    private readonly Guid _ownerId = Guid.NewGuid();
    private readonly Guid _partyId = Guid.NewGuid();
    private readonly Guid _albumId = Guid.NewGuid();
    private readonly Guid _linkId = Guid.NewGuid();
    private readonly Guid _participantId = Guid.NewGuid();
    private readonly Guid _blobId = Guid.NewGuid();

    public PartyPreSubmissionRacePostgresTests(PostgresContainerFixture fixture) => _fixture = fixture;

    public async Task InitializeAsync()
    {
        if (!_fixture.Available) return;
        _options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_fixture.ConnectionString!).Options;
        await _fixture.ResetDatabaseAsync();

        var now = DateTime.UtcNow;
        await using var db = NewContext();
        db.Users.Add(new User { Id = _ownerId, Email = $"h-{_ownerId:N}@example.com", DisplayName = "H", CreatedAt = now });
        db.Albums.Add(new Album { Id = _albumId, OwnerUserId = _ownerId, Name = "Festa", CreatedAt = now, UpdatedAt = now });
        PartySeed.Party(db, _partyId, _ownerId, _albumId, status: PartyStatuses.Published);
        db.PartyAlbumLinks.Add(new PartyAlbumLink
        {
            Id = _linkId, PartyId = _partyId, OwnerUserId = _ownerId, AlbumId = _albumId,
            TokenHash = new string('b', 64), Enabled = true, MaxPreSubmissionsPerGuest = 5,
            CreatedAt = now, UpdatedAt = now,
        });
        db.PartyParticipants.Add(new PartyParticipant
        {
            Id = _participantId, PartyAlbumLinkId = _linkId, TokenHash = new string('c', 64),
            CreatedAt = now, LastSeenAt = now,
        });
        db.BlobObjects.Add(new BlobObject
        {
            Id = _blobId, Sha256 = new string('f', 64), SizeBytes = 1, StorageKey = "objects/ff/ff/t",
            ReferenceCount = 1, CreatedAt = now,
        });
        await db.SaveChangesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [SkippableFact]
    public async Task Two_Requests_Of_One_Guest_Racing_For_The_Last_Slot_Spend_It_Once()
    {
        Skip.IfNot(_fixture.Available, "Docker is not available; integration test skipped.");
        await SetMaxAsync(1);
        for (var round = 0; round < 6; round++)
        {
            await ResetCountsAsync();
            await using var a = NewContext();
            await using var b = NewContext();
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var first = Task.Run(async () => { await gate.Task; return await SubmitAsync(a, 1); });
            var second = Task.Run(async () => { await gate.Task; return await SubmitAsync(b, 1); });
            gate.SetResult();
            var results = new[] { await first, await second };

            Assert.Equal(1, results.Sum(r => r.Accepted));
            Assert.Equal(1, results.Sum(r => r.QuotaRejected));
            Assert.Equal((1, 1), await CountsAsync());
        }
    }

    [SkippableFact]
    public async Task A_Budget_Lowered_During_A_Batch_Stops_It_At_That_Moment()
    {
        Skip.IfNot(_fixture.Available, "Docker is not available; integration test skipped.");
        await using var db = NewContext();
        var result = await SubmitAsync(db, 4, beforeAdmit: async i =>
        {
            if (i == 1) await SetMaxAsync(1); // the host, between the first and the second file
        });
        Assert.Equal(1, result.Accepted);
        Assert.Equal(3, result.QuotaRejected);
        Assert.Equal(0, result.Remaining);
        Assert.Equal((1, 1), await CountsAsync());
    }

    [SkippableFact]
    public async Task A_Host_Change_Waits_For_The_File_Being_Admitted()
    {
        Skip.IfNot(_fixture.Available, "Docker is not available; integration test skipped.");
        var admitted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var guestDb = NewContext();
        var guest = Task.Run(() => SubmitAsync(guestDb, 1, afterAdmit: async _ =>
        {
            admitted.SetResult();
            await release.Task;
        }));
        await admitted.Task.WaitAsync(TimeSpan.FromSeconds(15));

        // The host lowers the budget to 0 while that file holds the link's row.
        await using var hostDb = NewContext();
        var host = new PartyPreSubmissionService(hostDb, null!, new FixedPartyCapabilityPolicy(), TimeProvider.System)
            .UpdateSettingsAsync(_ownerId, _albumId, 0, null);
        await WaitForALockWaiterAsync();
        Assert.False(host.IsCompleted, "the host's change must wait for the file being admitted");

        release.SetResult();
        Assert.Equal(1, (await guest).Accepted);
        Assert.Equal(0, (await host)!.MaxPerGuest);
        Assert.Equal((1, 1), await CountsAsync());
    }

    [SkippableFact]
    public async Task A_Party_Starting_Waits_For_The_File_Being_Admitted_And_Then_Closes_The_Door()
    {
        Skip.IfNot(_fixture.Available, "Docker is not available; integration test skipped.");
        var admitted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var guestDb = NewContext();
        var guest = Task.Run(() => SubmitAsync(guestDb, 3, afterAdmit: async i =>
        {
            if (i != 0) return;
            admitted.SetResult();
            await release.Task;
        }));
        await admitted.Task.WaitAsync(TimeSpan.FromSeconds(15));

        await using var hostDb = NewContext();
        var start = new PartyService(hostDb, TimeProvider.System, new PartyStateEraser(hostDb), null!)
            .TransitionAsync(_ownerId, _partyId, PartyLifecycleAction.StartLive, 1);
        await WaitForALockWaiterAsync();
        Assert.False(start.IsCompleted, "starting the party must wait for the file being admitted");

        release.SetResult();
        var result = await guest;
        Assert.Equal(PartyMutationOutcome.Ok, (await start).Outcome);
        // The first file was in before the party started; the rest were not.
        Assert.Equal(1, result.Accepted);
        Assert.Equal(2, result.QuotaRejected);
        Assert.Equal((1, 1), await CountsAsync());
    }

    [SkippableFact]
    public async Task A_Link_Revoked_During_A_Batch_Takes_Nothing_More()
    {
        Skip.IfNot(_fixture.Available, "Docker is not available; integration test skipped.");
        await using var db = NewContext();
        var result = await SubmitAsync(db, 3, beforeAdmit: async i =>
        {
            if (i != 1) return;
            await using var host = NewContext();
            await host.PartyAlbumLinks.Where(l => l.Id == _linkId)
                .ExecuteUpdateAsync(s => s.SetProperty(l => l.RevokedAt, DateTime.UtcNow));
        });
        Assert.Equal(1, result.Accepted);
        Assert.Equal(2, result.QuotaRejected);
        Assert.Equal((1, 1), await CountsAsync());
    }

    [SkippableFact]
    public async Task A_Failure_Or_A_Cancellation_Between_Claim_And_Commit_Consumes_Nothing()
    {
        Skip.IfNot(_fixture.Available, "Docker is not available; integration test skipped.");
        await using (var db = NewContext())
        {
            var failed = await SubmitAsync(db, 1, afterAdmit: _ => throw new InvalidOperationException("disk gone"));
            Assert.Equal(0, failed.Accepted);
            Assert.Equal(1, failed.Rejected);
        }
        Assert.Equal((0, 0), await CountsAsync());

        using var cts = new CancellationTokenSource();
        await using (var db = NewContext())
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => SubmitAsync(db, 1, afterAdmit: _ =>
            {
                cts.Cancel();
                cts.Token.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            }, cancellationToken: cts.Token));
        }
        Assert.Equal((0, 0), await CountsAsync());
    }

    [SkippableFact]
    public async Task The_Party_Wide_Guard_Holds_However_Many_Browsers_Arrive()
    {
        Skip.IfNot(_fixture.Available, "Docker is not available; integration test skipped.");
        await using (var db = NewContext())
        {
            var now = DateTime.UtcNow;
            for (var i = 0; i < PartyPreSubmissionLimits.MaxPendingPerParty; i++)
            {
                var file = NewFile(db, now);
                db.PartyUploadItems.Add(new PartyUploadItem
                {
                    Id = Guid.NewGuid(), OwnerUserId = _ownerId, AlbumId = _albumId, PartyAlbumLinkId = _linkId,
                    FileItemId = file, IsPreSubmission = true, Status = PartyUploadStatuses.Pending, UploadedAt = now,
                });
            }
            await db.SaveChangesAsync();
        }
        await using var guest = NewContext();
        var result = await SubmitAsync(guest, 1);
        Assert.Equal(0, result.Accepted);
        Assert.Equal(1, result.QuotaRejected);
    }

    // --- the stand-in upload -------------------------------------------------

    private async Task<PartyPreSubmissionResultDto> SubmitAsync(
        AppDbContext db, int files,
        Func<int, Task>? beforeAdmit = null, Func<int, Task>? afterAdmit = null,
        CancellationToken cancellationToken = default)
    {
        var upload = new StandInUpload(db, _blobId, beforeAdmit, afterAdmit);
        var service = new PartyPreSubmissionService(db, upload, new FixedPartyCapabilityPolicy(), TimeProvider.System);
        var target = new PartyPreSubmissionTarget(_partyId, _ownerId, _albumId, _linkId, 5, _participantId, null);
        var forms = Enumerable.Range(0, files)
            .Select(i => (IFormFile)new FormFile(new MemoryStream([1]), 0, 1, "file", $"f{i}.jpg")
            {
                Headers = new HeaderDictionary(), ContentType = "image/jpeg",
            })
            .ToList();
        return await service.SubmitAsync(target, forms, ct => CurrentAsync(db, ct), cancellationToken);
    }

    // The door as it stands now: the link live, the party announced, the budget read fresh.
    private async Task<PartyPreSubmissionTarget?> CurrentAsync(AppDbContext db, CancellationToken ct)
    {
        var link = await db.PartyAlbumLinks.AsNoTracking()
            .Where(l => l.Id == _linkId && l.Enabled && l.RevokedAt == null)
            .Select(l => new { l.MaxPreSubmissionsPerGuest })
            .FirstOrDefaultAsync(ct);
        var announced = await db.Parties.AsNoTracking()
            .AnyAsync(p => p.Id == _partyId && p.Status == PartyStatuses.Published, ct);
        return link is null || !announced || link.MaxPreSubmissionsPerGuest <= 0
            ? null
            : new PartyPreSubmissionTarget(_partyId, _ownerId, _albumId, _linkId,
                link.MaxPreSubmissionsPerGuest, _participantId, null);
    }

    private sealed class StandInUpload(
        AppDbContext db, Guid blobId, Func<int, Task>? beforeAdmit, Func<int, Task>? afterAdmit) : IPartyUploadService
    {
        private int _index;

        public async Task<PartyUploadOutcome> UploadAsync(
            Guid ownerUserId, Guid albumId, string fileName, string? declaredContentType, long declaredLength,
            Stream content, Guid? partyAlbumLinkId = null, bool requireApproval = false, Guid? participantId = null,
            int maxPhotos = 0, int maxVideos = 0, CancellationToken cancellationToken = default,
            PartyPreSubmission? preSubmission = null)
        {
            var index = _index++;
            var file = NewFile(db, DateTime.UtcNow, ownerUserId, blobId);
            await db.SaveChangesAsync(cancellationToken);

            await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                if (beforeAdmit is not null) await beforeAdmit(index);
                if (!await preSubmission!.Admit(cancellationToken))
                {
                    await tx.RollbackAsync(cancellationToken);
                    return PartyUploadOutcome.QuotaPhotoExhausted;
                }
                if (afterAdmit is not null) await afterAdmit(index);
                db.PartyUploadItems.Add(new PartyUploadItem
                {
                    Id = Guid.NewGuid(), OwnerUserId = ownerUserId, AlbumId = albumId,
                    PartyAlbumLinkId = partyAlbumLinkId, PartyParticipantId = preSubmission.ParticipantId,
                    FileItemId = file, IsPreSubmission = true, Status = PartyUploadStatuses.Pending,
                    UploadedAt = DateTime.UtcNow,
                });
                await db.SaveChangesAsync(cancellationToken);
                await tx.CommitAsync(cancellationToken);
                return PartyUploadOutcome.AcceptedPhoto;
            }
            catch (OperationCanceledException)
            {
                db.ChangeTracker.Clear();
                throw;
            }
            catch
            {
                db.ChangeTracker.Clear();
                return PartyUploadOutcome.Failed;
            }
        }
    }

    // --- helpers -------------------------------------------------------------

    private Guid NewFile(AppDbContext db, DateTime now) => NewFile(db, now, _ownerId, _blobId);

    private static Guid NewFile(AppDbContext db, DateTime now, Guid owner, Guid blob)
    {
        var id = Guid.NewGuid();
        db.FileItems.Add(new FileItem
        {
            Id = id, OwnerUserId = owner, BlobObjectId = blob, Name = $"{id:N}.jpg", MimeType = "image/jpeg",
            SizeBytes = 1, Width = 10, Height = 10, CreatedAt = now, EffectiveDateTaken = now,
        });
        return id;
    }

    private async Task SetMaxAsync(int max)
    {
        await using var db = NewContext();
        await db.PartyAlbumLinks.Where(l => l.Id == _linkId)
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.MaxPreSubmissionsPerGuest, max));
    }

    private async Task ResetCountsAsync()
    {
        await using var db = NewContext();
        await db.PartyUploadItems.Where(u => u.AlbumId == _albumId).ExecuteDeleteAsync();
        await db.PartyParticipants.Where(p => p.Id == _participantId)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.PreSubmissionCount, 0));
    }

    // (the guest's counter, the stored pre-party rows)
    private async Task<(int Counter, int Rows)> CountsAsync()
    {
        await using var db = NewContext();
        var counter = await db.PartyParticipants.AsNoTracking()
            .Where(p => p.Id == _participantId).Select(p => p.PreSubmissionCount).SingleAsync();
        var rows = await db.PartyUploadItems.AsNoTracking().CountAsync(u => u.AlbumId == _albumId && u.IsPreSubmission);
        return (counter, rows);
    }

    private async Task WaitForALockWaiterAsync()
    {
        await using var probe = new NpgsqlConnection(_fixture.ConnectionString);
        await probe.OpenAsync();
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            await using var command = new NpgsqlCommand(
                "SELECT count(*) FROM pg_stat_activity WHERE wait_event_type = 'Lock' AND datname = current_database()",
                probe);
            if ((long)(await command.ExecuteScalarAsync())! > 0) return;
            await Task.Delay(20);
        }
        Assert.Fail("the second request never reached the party link's row lock");
    }

    private AppDbContext NewContext() => new(_options!);
}
