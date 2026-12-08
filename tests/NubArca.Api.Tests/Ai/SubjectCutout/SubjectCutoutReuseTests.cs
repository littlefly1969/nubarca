using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NubArca.Api.Access;
using NubArca.Api.Ai.SubjectCutout;
using NubArca.Api.Data;
using NubArca.Api.Domain;
using NubArca.Api.Files;
using NubArca.Api.Lithophanes;
using NubArca.Api.Storage;
using NubArca.Api.Tests.Endpoints;
using NubArca.Api.Tests.Metadata;

namespace NubArca.Api.Tests.Ai.SubjectCutout;

// One inference per shown cutout: rendering it with a bubble, copying,
// downloading and saving reuse it, only for its owner, only while the photo is
// still theirs and unchanged, and only for a while. And the waiting list counts
// only what it shows.
public sealed class SubjectCutoutReuseTests : IDisposable
{
    private readonly SqliteWebApplicationFactory _factory;
    private readonly CountingModel _model = new();
    private readonly ManualClock _clock = new();

    public SubjectCutoutReuseTests()
    {
        _factory = new SqliteWebApplicationFactory(new Dictionary<string, string?>
        {
            ["Ai:SubjectCutout:QueueTimeoutSeconds"] = "0",
        });
        _factory.ConfigureExtraServices = services =>
        {
            services.Replace(ServiceDescriptor.Singleton<ISubjectMaskModel>(_model));
            services.Replace(ServiceDescriptor.Singleton(new SubjectCutoutCache(_clock)));
        };
        _factory.EnsureDatabaseCreated();
    }

    public void Dispose() => _factory.Dispose();

    private async Task<FileItem> UploadAsync(Guid ownerId, int size = 120, string name = "p.png")
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IFileItemService>()
            .CreateAsync(ownerId, null, name, "image/png", new MemoryStream(ImageFixtures.PlainPng(size, size)));
    }

    private async Task WithDbAsync(Func<AppDbContext, Task> work)
    {
        using var scope = _factory.Services.CreateScope();
        await work(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private Task<(Guid, HttpClient)> LabClientAsync(string email = "lab@example.com") =>
        _factory.CreatePermissionClientAsync(email, Permissions.LaboratoryAccess, Permissions.LaboratoryCutout);

    private static readonly object Bubble = new
    {
        point = (object?)null, text = "Ciao!",
        layout = new { mode = "bubble", x = 0.5, y = 0.5, width = 0.6, height = 0.4, tail = "left", shape = "cloud", opacity = 0.5 },
    };

    [Fact]
    public async Task Shown_rendered_copied_downloaded_and_saved_cutouts_come_from_one_inference()
    {
        var (owner, client) = await LabClientAsync();
        var photo = await UploadAsync(owner);

        var shown = await (await client.PostAsync($"/api/files/{photo.Id}/subject-cutout", null)).Content.ReadAsByteArrayAsync();
        var rendered = await client.PostAsJsonAsync($"/api/lab/cutout/{photo.Id}/render", Bubble);
        rendered.EnsureSuccessStatusCode();
        var again = await client.PostAsJsonAsync($"/api/lab/cutout/{photo.Id}/render", Bubble); // copy, then download
        var plainSaved = await client.PostAsync($"/api/files/{photo.Id}/subject-cutout/save", null);
        var saved = await client.PostAsJsonAsync($"/api/lab/cutout/{photo.Id}/save", Bubble);
        Assert.Equal(HttpStatusCode.Created, saved.StatusCode);
        Assert.Equal(HttpStatusCode.Created, plainSaved.StatusCode);
        Assert.Equal(1, _model.Runs);

        // The saved files are the bytes that were shown and rendered.
        var renderedBytes = await rendered.Content.ReadAsByteArrayAsync();
        Assert.Equal(renderedBytes, await again.Content.ReadAsByteArrayAsync());
        var file = (await saved.Content.ReadFromJsonAsync<FileSummary>())!;
        Assert.Equal(renderedBytes, await client.GetByteArrayAsync($"/api/files/{file.Id}/content"));
        var plain = (await plainSaved.Content.ReadFromJsonAsync<FileSummary>())!;
        Assert.Equal(shown, await client.GetByteArrayAsync($"/api/files/{plain.Id}/content"));
        // Saved through the ordinary ingest, next to the photo; the photo is untouched.
        await WithDbAsync(async db =>
        {
            var row = await db.FileItems.AsNoTracking().SingleAsync(x => x.Id == file.Id);
            Assert.Equal(photo.ParentFolderId, row.ParentFolderId);
            Assert.Equal(photo.BlobObjectId, (await db.FileItems.AsNoTracking().SingleAsync(x => x.Id == photo.Id)).BlobObjectId);
        });
    }

    [Fact]
    public async Task A_new_point_runs_again_and_each_point_keeps_its_own_result()
    {
        var (owner, client) = await LabClientAsync();
        var photo = await UploadAsync(owner);
        var model = _factory.Services.GetRequiredService<ISubjectPointModel>();
        if (model.UnavailableReason() is not null)
        {
            // Without the point model, a point is refused before any inference.
            var refused = await client.PostAsJsonAsync($"/api/files/{photo.Id}/subject-cutout", new { point = new { x = 0.5, y = 0.5 } });
            Assert.Equal(HttpStatusCode.ServiceUnavailable, refused.StatusCode);
            Assert.Equal(0, _model.Runs);
            return;
        }
        await client.PostAsync($"/api/files/{photo.Id}/subject-cutout", null);
        await client.PostAsJsonAsync($"/api/files/{photo.Id}/subject-cutout", new { point = new { x = 0.5, y = 0.5 } });
        await client.PostAsJsonAsync($"/api/files/{photo.Id}/subject-cutout", new { point = new { x = 0.5, y = 0.5 } });
        await client.PostAsync($"/api/files/{photo.Id}/subject-cutout", null);
        Assert.Equal(2, _model.Runs);
    }

    [Fact]
    public async Task An_entry_expires_and_a_changed_photo_is_never_served_from_memory()
    {
        var (owner, client) = await LabClientAsync();
        var photo = await UploadAsync(owner);
        await client.PostAsync($"/api/files/{photo.Id}/subject-cutout", null);
        _clock.Advance(SubjectCutoutCache.DefaultLifetime + TimeSpan.FromSeconds(1));
        await client.PostAsync($"/api/files/{photo.Id}/subject-cutout", null);
        Assert.Equal(2, _model.Runs);

        // Other bytes behind the same file (a new version): another key.
        var other = await UploadAsync(owner, 160, "other.png");
        await WithDbAsync(db => db.FileItems.Where(x => x.Id == photo.Id)
            .ExecuteUpdateAsync(x => x.SetProperty(f => f.BlobObjectId, other.BlobObjectId)));
        await WithDbAsync(db => db.FileThumbnails.Where(x => x.FileItemId == photo.Id).ExecuteDeleteAsync());
        await client.PostAsync($"/api/files/{photo.Id}/subject-cutout", null);
        Assert.Equal(3, _model.Runs);
    }

    [Fact]
    public async Task Memory_never_answers_another_owner_or_a_photo_that_left_its_owner()
    {
        var (alice, aliceClient) = await LabClientAsync("alice@example.com");
        var (_, bobClient) = await LabClientAsync("bob@example.com");
        var photo = await UploadAsync(alice);
        Assert.Equal(HttpStatusCode.OK, (await aliceClient.PostAsync($"/api/files/{photo.Id}/subject-cutout", null)).StatusCode);

        foreach (var route in new[] { $"/api/files/{photo.Id}/subject-cutout", $"/api/files/{photo.Id}/subject-cutout/save" })
            Assert.Equal(HttpStatusCode.NotFound, (await bobClient.PostAsync(route, null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bobClient.PostAsJsonAsync($"/api/lab/cutout/{photo.Id}/render", Bubble)).StatusCode);

        // Trashed: refused although the cutout is still in memory.
        await WithDbAsync(db => db.FileItems.Where(x => x.Id == photo.Id)
            .ExecuteUpdateAsync(x => x.SetProperty(f => f.DeletedAt, DateTime.UtcNow)));
        Assert.Equal(HttpStatusCode.NotFound, (await aliceClient.PostAsync($"/api/files/{photo.Id}/subject-cutout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await aliceClient.PostAsJsonAsync($"/api/lab/cutout/{photo.Id}/render", Bubble)).StatusCode);
        Assert.Equal(1, _model.Runs);
        Assert.Equal(0, _factory.Services.GetRequiredService<SubjectCutoutCache>().Count);

        // A permission withdrawn closes the Laboratory routes whatever is cached.
        var (carol, carolClient) = await _factory.CreatePermissionClientAsync("carol@example.com", Permissions.LaboratoryAccess);
        var carolPhoto = await UploadAsync(carol);
        Assert.Equal(HttpStatusCode.Forbidden, (await carolClient.PostAsJsonAsync($"/api/lab/cutout/{carolPhoto.Id}/render", Bubble)).StatusCode);
    }

    [Fact]
    public async Task A_failed_inference_is_not_remembered_and_a_retry_runs_again()
    {
        var (owner, client) = await LabClientAsync();
        var photo = await UploadAsync(owner);
        _model.Subject = false;
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await client.PostAsync($"/api/files/{photo.Id}/subject-cutout", null)).StatusCode);
        _model.Subject = true;
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/files/{photo.Id}/subject-cutout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/files/{photo.Id}/subject-cutout", null)).StatusCode);
        Assert.Equal(2, _model.Runs);
    }

    [Fact]
    public void The_cache_is_bounded_in_bytes_and_isolated_by_every_part_of_its_key()
    {
        var clock = new ManualClock();
        var cache = new SubjectCutoutCache(clock, budgetBytes: 1000, lifetime: TimeSpan.FromMinutes(1));
        SubjectCutoutImage Image(int bytes) => new(new byte[bytes], 1, 1, new SubjectCutoutRegion(0, 0, 1, 1));
        var owner = Guid.NewGuid(); var file = Guid.NewGuid(); var blob = Guid.NewGuid();
        var key = new SubjectCutoutCacheKey(owner, file, blob, null, null, "m");
        cache.Set(key, Image(400));
        Assert.NotNull(cache.Get(key));
        foreach (var other in new[]
                 {
                     key with { OwnerUserId = Guid.NewGuid() }, key with { FileItemId = Guid.NewGuid() },
                     key with { BlobObjectId = Guid.NewGuid() }, key with { PointX = .5f, PointY = .5f },
                     key with { Model = "other" },
                 })
            Assert.Null(cache.Get(other));
        var second = key with { FileItemId = Guid.NewGuid() };
        var third = key with { FileItemId = Guid.NewGuid() };
        cache.Set(second, Image(400));
        cache.Get(key); // most recently used: the second is the oldest now
        cache.Set(third, Image(400));
        Assert.True(cache.Bytes <= 1000);
        Assert.NotNull(cache.Get(key));
        Assert.Null(cache.Get(second));
        cache.Set(key with { Model = "huge" }, Image(2000)); // larger than the budget: not kept
        Assert.Null(cache.Get(key with { Model = "huge" }));
        cache.Forget(owner, file);
        Assert.Null(cache.Get(key));
        clock.Advance(TimeSpan.FromMinutes(2));
        Assert.Null(cache.Get(third));
        cache.Set(key, Image(10));
        Assert.Equal(10, cache.Bytes); // the expired entry was dropped
    }

    // ---- the waiting list ---------------------------------------------------------

    private async Task<List<Guid>> PhotosAsync(Guid owner, FileItem template, int count)
    {
        var ids = new List<Guid>();
        await WithDbAsync(async db =>
        {
            for (var i = 0; i < count; i++)
            {
                var id = Guid.NewGuid(); ids.Add(id);
                db.FileItems.Add(new FileItem
                {
                    Id = id, OwnerUserId = owner, BlobObjectId = template.BlobObjectId, Name = $"q{i}-{id:N}.png",
                    MimeType = "image/png", SizeBytes = template.SizeBytes, CreatedAt = DateTime.UtcNow,
                    EffectiveDateTaken = DateTime.UtcNow, EffectiveDateTakenSource = template.EffectiveDateTakenSource,
                });
            }
            await db.SaveChangesAsync();
        });
        return ids;
    }

    [Fact]
    public async Task Hidden_photos_never_fill_the_waiting_list_and_come_back_when_restored()
    {
        var (owner, client) = await LabClientAsync();
        var template = await UploadAsync(owner);
        var photos = await PhotosAsync(owner, template, SubjectCutoutQueue.MaxItems + 1);
        var first = photos.Take(SubjectCutoutQueue.MaxItems).ToList();
        var add = await (await client.PostAsJsonAsync("/api/lab/cutout/queue", new { fileItemIds = first })).Content
            .ReadFromJsonAsync<LithophaneQueueResult>();
        Assert.Equal(SubjectCutoutQueue.MaxItems, add!.Added.Count);
        // Full: the next one is refused.
        var full = await (await client.PostAsJsonAsync("/api/lab/cutout/queue", new { fileItemIds = new[] { photos[^1] } })).Content
            .ReadFromJsonAsync<LithophaneQueueResult>();
        Assert.Equal("queue_full", Assert.Single(full!.Skipped).Reason);

        // Ten go to the trash: hidden from the list, and no longer holding slots.
        var trashed = first.Take(10).ToList();
        await WithDbAsync(db => db.FileItems.Where(x => trashed.Contains(x.Id))
            .ExecuteUpdateAsync(x => x.SetProperty(f => f.DeletedAt, DateTime.UtcNow)));
        var listed = await client.GetFromJsonAsync<List<LithophaneQueueEntry>>("/api/lab/cutout/queue");
        Assert.Equal(SubjectCutoutQueue.MaxItems - 10, listed!.Count);
        var room = await (await client.PostAsJsonAsync("/api/lab/cutout/queue", new { fileItemIds = new[] { photos[^1] } })).Content
            .ReadFromJsonAsync<LithophaneQueueResult>();
        Assert.Equal(photos[^1], Assert.Single(room!.Added));

        // Restored: back in their original place, oldest first.
        await WithDbAsync(db => db.FileItems.IgnoreQueryFilters().Where(x => trashed.Contains(x.Id))
            .ExecuteUpdateAsync(x => x.SetProperty(f => f.DeletedAt, (DateTime?)null)));
        listed = await client.GetFromJsonAsync<List<LithophaneQueueEntry>>("/api/lab/cutout/queue");
        Assert.Equal(trashed, listed!.Take(10).Select(x => x.FileItemId).ToList());

        // Deleted for good: the reference goes with the file.
        await WithDbAsync(db => db.FileItems.IgnoreQueryFilters().Where(x => x.Id == trashed[0]).ExecuteDeleteAsync());
        await WithDbAsync(async db => Assert.False(await db.SubjectCutoutQueueItems.AnyAsync(x => x.FileItemId == trashed[0])));

        // Another owner's list is their own.
        var (other, otherClient) = await LabClientAsync("other@example.com");
        Assert.Empty((await otherClient.GetFromJsonAsync<List<LithophaneQueueEntry>>("/api/lab/cutout/queue"))!);
        var foreign = await (await otherClient.PostAsJsonAsync("/api/lab/cutout/queue", new { fileItemIds = new[] { photos[0] } })).Content
            .ReadFromJsonAsync<LithophaneQueueResult>();
        Assert.Equal("not_a_photo", Assert.Single(foreign!.Skipped).Reason);
        _ = other;
    }

    [Fact]
    public async Task The_lithophane_list_counts_only_what_it_shows_too()
    {
        var (owner, client) = await _factory.CreatePermissionClientAsync("litho@example.com",
            Permissions.LaboratoryAccess, Permissions.LaboratoryLithophanes);
        var template = await UploadAsync(owner);
        var photos = await PhotosAsync(owner, template, LithophaneService.MaxQueueItems + 1);
        await client.PostAsJsonAsync("/api/lithophanes/queue", new { fileItemIds = photos.Take(LithophaneService.MaxQueueItems) });
        var hidden = photos[0];
        await WithDbAsync(db => db.FileItems.Where(x => x.Id == hidden)
            .ExecuteUpdateAsync(x => x.SetProperty(f => f.DeletedAt, DateTime.UtcNow)));
        var room = await (await client.PostAsJsonAsync("/api/lithophanes/queue", new { fileItemIds = new[] { photos[^1] } })).Content
            .ReadFromJsonAsync<LithophaneQueueResult>();
        Assert.Equal(photos[^1], Assert.Single(room!.Added));
    }

    private sealed class ManualClock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now += by;
    }

    private sealed class CountingModel : ISubjectMaskModel
    {
        public volatile bool Subject = true;
        private int _runs;
        public int Runs => _runs;
        public string? UnavailableReason() => null;
        public float[] PredictLogits(float[] input, int size)
        {
            Interlocked.Increment(ref _runs);
            var quarter = size / 4;
            return SubjectCutoutImagingTests.Square(size, (x, y) =>
                Subject && x >= quarter && x < size - quarter && y >= quarter && y < size - quarter ? 12f : -12f);
        }
    }
}
