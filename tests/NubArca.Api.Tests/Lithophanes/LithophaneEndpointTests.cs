using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NubArca.Api.Access;
using NubArca.Api.Data;
using NubArca.Api.Domain;
using NubArca.Api.Files;
using NubArca.Api.Jobs;
using NubArca.Api.Jobs.Handlers;
using NubArca.Api.Lithophanes;
using NubArca.Api.Print;
using NubArca.Api.Storage;
using NubArca.Api.Tests.Endpoints;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace NubArca.Api.Tests.Lithophanes;

public sealed class LithophaneEndpointTests
{
    private static readonly LithophaneSettings Fast = new() { DiameterMm = 40, OpeningMm = 10, ResolutionMm = 1 };
    private const string Root = "/api/lithophanes";
    private static SqliteWebApplicationFactory Factory(bool sliced = false)
    {
        var f = new SqliteWebApplicationFactory(sliced ? new Dictionary<string, string?>
        {
            ["Jobs:MaintenanceSliceItemBudget"] = "1",
        } : null);
        f.EnsureDatabaseCreated(); return f;
    }

    private static async Task<Guid> Upload(HttpClient client, string name = "portrait.png")
    {
        using var image = new Image<Rgba32>(64, 40, new Rgba32(110, 70, 160));
        using var bytes = new MemoryStream(); await image.SaveAsPngAsync(bytes);
        using var part = new ByteArrayContent(bytes.ToArray());
        part.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        using var form = new MultipartFormDataContent { { part, "file", name } };
        var response = await client.PostAsync("/api/files", form); response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<FileSummary>())!.Id;
    }
    private static async Task<LithophaneSummary> Create(HttpClient c, Guid file, Guid? requestId = null, LithophaneSettings? settings = null)
    {
        var r = await c.PostAsJsonAsync(Root, new LithophaneCreateRequest(file, requestId ?? Guid.NewGuid(), settings ?? Fast));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<LithophaneSummary>())!;
    }
    private static async Task Step(SqliteWebApplicationFactory f)
    {
        using var scope = f.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<JobProcessor>().ProcessAvailableAsync(1);
    }
    private static async Task Advance(SqliteWebApplicationFactory f, Guid projectId, int slice)
    {
        for (var i = 0; i < 50; i++)
        {
            using var scope = f.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var jobId = await db.LithophaneProjects.Where(x => x.Id == projectId).Select(x => x.JobId).SingleAsync();
            var job = await db.BackgroundJobs.AsNoTracking().SingleAsync(x => x.Id == jobId);
            if (job.SliceNumber >= slice || JobStatuses.IsTerminal(job.Status)) return;
            await Step(f); // foreground post-upload jobs must be allowed to run first
        }
        Assert.Fail("Expected lithophane slice did not run.");
    }
    private static async Task<LithophaneSummary> Finish(SqliteWebApplicationFactory f, HttpClient c, Guid id)
    {
        for (var i = 0; i < 100; i++)
        {
            var result = await c.GetFromJsonAsync<LithophaneSummary>($"{Root}/{id}");
            if (result!.Status is "ready" or "failed" or "cancelled") return result;
            await Step(f);
        }
        throw new Exception("Lithophane did not finish within bounded test slices.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Real_Workflow_Resumes_Across_Scopes_And_Download_Matches_The_Preview_Map(bool collar)
    {
        var settings = Fast with { BaseCollar = collar };
        using var f = Factory(sliced: true);
        var (_, c) = await f.CreateAuthenticatedClientAsync();
        var file = await Upload(c);
        var previewResponse = await c.PostAsJsonAsync($"{Root}/preview", new LithophanePreviewRequest(file, settings));
        previewResponse.EnsureSuccessStatusCode();
        var preview = (await previewResponse.Content.ReadFromJsonAsync<LithophanePreview>())!;
        // 64×40 photo in a 160°×110° area: below contain the map no longer changes.
        Assert.Equal(PhotoPlacementGeometry.ContainZoom(64d / 40, 160d / 110), preview.MinimumZoom!.Value, 9);
        var project = await Create(c, file, settings: settings);
        Assert.Equal(collar, project.Settings.BaseCollar);
        await Advance(f, project.Id, 1); // one preprocessing unit, then continuation
        using (var scope = f.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var job = await db.BackgroundJobs.SingleAsync(x => x.Type == JobTypes.LithophaneGenerate);
            Assert.Equal(JobStatuses.Queued, job.Status); Assert.Equal(1, job.SliceNumber);
            Assert.NotNull(job.CheckpointJson);
            Assert.Equal(JobScheduling.Normal, job.Priority);
        }
        await Advance(f, project.Id, 2);
        using (var scope = f.Services.CreateScope())
        {
            // The strip committed, but the worker died before committing the
            // matching queue checkpoint. Recovery uses durable strip ownership.
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.BackgroundJobs.Where(x => x.Type == JobTypes.LithophaneGenerate)
                .ExecuteUpdateAsync(x => x.SetProperty(j => j.Status, JobStatuses.Running)
                    .SetProperty(j => j.LockOwner, "lost-test-worker")
                    .SetProperty(j => j.LeaseUntil, DateTime.UtcNow.AddMinutes(-5))
                    .SetProperty(j => j.CheckpointJson, (string?)null));
        }
        var ready = await Finish(f, c, project.Id);
        Assert.Equal("ready", ready.Status); Assert.True(ready.DownloadReady);
        Assert.Equal(ready.TotalRows, ready.CompletedRows);
        using (var scope = f.Services.CreateScope())
        {
            // The committed STL releases its assembly checkpoints and their bytes.
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Empty(await db.LithophaneStrips.ToListAsync());
            var service = scope.ServiceProvider.GetRequiredService<StorageReconciliationService>();
            var audit = await service.RunAsync(new() { DryRun = true, DeleteOrphans = false, MinimumOrphanAge = TimeSpan.Zero });
            Assert.Equal(0, audit.OrphanPhysicalObjects);
        }
        var download = await c.GetAsync($"{Root}/{project.Id}/download");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("model/stl", download.Content.Headers.ContentType!.MediaType);
        Assert.Equal("no-store", download.Headers.CacheControl!.ToString());
        var actual = await download.Content.ReadAsByteArrayAsync();
        // The same photograph the upload sent, mapped exactly as the worker does.
        using var photo = new Image<Rgba32>(64, 40, new Rgba32(110, 70, 160));
        using var map = LithophaneImage.CreateMap(photo, settings);
        using var expected = new MemoryStream(); var grid = new LithophaneGrid(settings);
        LithophaneMesh.WriteHeader(expected, grid); LithophaneMesh.WriteStrip(expected, settings, map, 0, grid.Rows);
        Assert.Equal(expected.ToArray(), actual);
        Assert.Equal(grid.BaseHeightMm / grid.Radius, preview.BaseHeightRatio, 9);
        Assert.Equal(grid.BaseRadiusMm / grid.Radius, preview.BaseRadiusRatio, 9);
        Assert.Equal(grid.TriangleCount, preview.TriangleCount);
        Assert.Equal(actual.Length, preview.SizeBytes);
        var saved = (await c.GetFromJsonAsync<LithophanePreview>($"{Root}/{project.Id}/preview"))!;
        Assert.Equal(preview.ImageBase64, saved.ImageBase64);
        Assert.Equal(preview.BaseHeightRatio, saved.BaseHeightRatio);
        Assert.Equal(preview.BaseRadiusRatio, saved.BaseRadiusRatio);
        Assert.Equal(preview.BaseTransmission, saved.BaseTransmission);
        Assert.Null(saved.MinimumZoom);
        var raw = await c.GetStringAsync($"{Root}/{project.Id}");
        foreach (var forbidden in new[] { "storageKey", "blobObjectId", "sha256", "payloadJson", "checkpointJson", "/storage/", "lockOwner" })
            Assert.DoesNotContain(forbidden, raw, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Panel_preview_and_sliced_download_share_settings_image_and_dimensions()
    {
        using var f = Factory(sliced: true);
        var (_, owner) = await f.CreateAuthenticatedClientAsync();
        var (_, other) = await f.CreateAuthenticatedClientAsync("other-panel@example.com");
        var file = await Upload(owner);
        var panel = new LithophanePanelSettings(42, 26, 1, 90, true);
        var settings = new LithophaneSettings { Panel = panel, ResolutionMm = 1, MaxThicknessMm = 3.2 };
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Root,
            new LithophaneCreateRequest(null, Guid.NewGuid(), settings))).StatusCode);
        var response = await owner.PostAsJsonAsync($"{Root}/preview", new LithophanePreviewRequest(file, settings));
        response.EnsureSuccessStatusCode();
        var fresh = (await response.Content.ReadFromJsonAsync<LithophanePreview>())!;
        Assert.Equal(panel, fresh.Panel);
        Assert.Equal(PhotoPlacementGeometry.ContainZoom(40d / 64, 40d / 24), fresh.MinimumZoom!.Value, 9);
        using var light = Image.Load<L8>(Convert.FromBase64String(fresh.ImageBase64));
        Assert.Equal(43, light.Width);
        Assert.Equal(27, light.Height);

        var key = Guid.NewGuid();
        var project = await Create(owner, file, key, settings);
        Assert.Equal(project.Id, (await Create(owner, file, key, settings)).Id);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(Root,
            new LithophaneCreateRequest(file, key, settings with { Panel = panel with { WidthMm = 45 } }))).StatusCode);
        var ready = await Finish(f, owner, project.Id);
        Assert.Equal("ready", ready.Status);
        Assert.Equal(settings, ready.Settings);
        Assert.Equal(26, ready.CompletedRows);
        var saved = (await owner.GetFromJsonAsync<LithophanePreview>($"{Root}/{project.Id}/preview"))!;
        Assert.Equal(fresh with { MinimumZoom = null }, saved);
        var path = $"{Root}/{project.Id}/download";
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"{Root}/{project.Id}/cap")).StatusCode);
        var actual = await owner.GetByteArrayAsync(path);
        Assert.Equal(fresh.SizeBytes, actual.Length);
        using var photo = new Image<Rgba32>(64, 40, new Rgba32(110, 70, 160));
        using var map = LithophaneImage.CreateMap(photo, settings);
        using var expected = new MemoryStream();
        var grid = new LithophaneGrid(settings);
        LithophaneMesh.WriteHeader(expected, grid);
        LithophaneMesh.WriteStrip(expected, settings, map, 0, grid.Rows);
        Assert.Equal(expected.ToArray(), actual);
    }

    [Fact]
    public async Task Words_Only_Need_No_Photo_And_The_Download_Matches_The_Preview_Map()
    {
        using var f = Factory();
        var (_, c) = await f.CreateAuthenticatedClientAsync();
        var words = Fast with { Text = "Buon\nNatale", TextFont = "script", TextHeightMm = 6 };
        // No photograph and no words: nothing to make.
        Assert.Equal(HttpStatusCode.BadRequest,
            (await c.PostAsJsonAsync(Root, new LithophaneCreateRequest(null, Guid.NewGuid(), Fast))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await c.PostAsJsonAsync($"{Root}/preview", new LithophanePreviewRequest(null, Fast))).StatusCode);

        var previewResponse = await c.PostAsJsonAsync($"{Root}/preview", new LithophanePreviewRequest(null, words));
        previewResponse.EnsureSuccessStatusCode();
        var preview = (await previewResponse.Content.ReadFromJsonAsync<LithophanePreview>())!;
        Assert.Null(preview.MinimumZoom);

        var requestId = Guid.NewGuid();
        var created = await c.PostAsJsonAsync(Root, new LithophaneCreateRequest(null, requestId, words));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var project = (await created.Content.ReadFromJsonAsync<LithophaneSummary>())!;
        Assert.Null(project.FileItemId);
        Assert.Equal("Buon Natale", project.Name);
        // A retry is idempotent; the same id with a photograph is a different request.
        var again = await c.PostAsJsonAsync(Root, new LithophaneCreateRequest(null, requestId, words));
        Assert.Equal(project.Id, (await again.Content.ReadFromJsonAsync<LithophaneSummary>())!.Id);
        var file = await Upload(c);
        Assert.Equal(HttpStatusCode.Conflict,
            (await c.PostAsJsonAsync(Root, new LithophaneCreateRequest(file, requestId, words))).StatusCode);

        var ready = await Finish(f, c, project.Id);
        Assert.Equal("ready", ready.Status);
        var actual = await c.GetByteArrayAsync($"{Root}/{project.Id}/download");
        using var map = LithophaneImage.CreateMap(null, words);
        using var expected = new MemoryStream(); var grid = new LithophaneGrid(words);
        LithophaneMesh.WriteHeader(expected, grid); LithophaneMesh.WriteStrip(expected, words, map, 0, grid.Rows);
        Assert.Equal(expected.ToArray(), actual);
        var saved = (await c.GetFromJsonAsync<LithophanePreview>($"{Root}/{project.Id}/preview"))!;
        Assert.Equal(preview.ImageBase64, saved.ImageBase64);
    }

    [Fact]
    public async Task Idempotency_Is_Owner_Scoped_And_Rejects_A_Changed_Request()
    {
        using var f = Factory(); var (_, c) = await f.CreateAuthenticatedClientAsync();
        var file = await Upload(c); var key = Guid.NewGuid();
        var first = await Create(c, file, key); var repeat = await Create(c, file, key);
        Assert.Equal(first.Id, repeat.Id);
        var conflict = await c.PostAsJsonAsync(Root, new LithophaneCreateRequest(file, key, Fast with { DiameterMm = 45 }));
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        using var scope = f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.LithophaneProjects.CountAsync());
        Assert.Equal(1, await db.BackgroundJobs.CountAsync(x => x.Type == JobTypes.LithophaneGenerate));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Hanging_Workflow_Persists_Crop_And_Offers_A_Private_Complete_Cap(bool internalFit, bool brim)
    {
        using var f = Factory(sliced: true);
        var (ownerId, owner) = await f.CreatePermissionClientAsync("hanging@example.com", Permissions.LaboratoryAccess, Permissions.LaboratoryLithophanes);
        var (_, other) = await f.CreateAuthenticatedClientAsync("other-hanging@example.com");
        var file = await Upload(owner);
        var s = Fast with { ExternalRelief = true, Hanging = true, PrintAnchor = !internalFit, InternalFit = internalFit, PrintBrim = brim,
            OpeningMm = 20, BackgroundThicknessMm = 0.8, FrameAspect = 1, PictureScale = 0.7, Zoom = 2 };
        var key = Guid.NewGuid();
        var project = await Create(owner, file, key, s);
        Assert.Equal(s, project.Settings);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"{Root}/{project.Id}/cap")).StatusCode);
        var preview = await owner.PostAsJsonAsync($"{Root}/preview", new LithophanePreviewRequest(file, s));
        preview.EnsureSuccessStatusCode();
        var fresh = (await preview.Content.ReadFromJsonAsync<LithophanePreview>())!;
        Assert.True(fresh.Hanging); Assert.True(fresh.ExternalRelief);
        Assert.Equal(internalFit ? 2 / (s.DiameterMm / 2) : 0, fresh.FitDepthRatio, 9);
        Assert.Equal(s.InnerRadiusMm / (s.DiameterMm / 2), fresh.InnerRadiusRatio, 9);
        var ready = await Finish(f, owner, project.Id);
        Assert.Equal("ready", ready.Status);
        var response = await owner.GetAsync($"{Root}/{project.Id}/cap");
        response.EnsureSuccessStatusCode();
        Assert.Equal("model/stl", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("no-store", response.Headers.CacheControl!.ToString());
        using var expected = new MemoryStream(); LithophaneCap.Write(expected, s);
        Assert.Equal(expected.ToArray(), await response.Content.ReadAsByteArrayAsync());
        var saved = (await owner.GetFromJsonAsync<LithophanePreview>($"{Root}/{project.Id}/preview"))!;
        Assert.Equal(fresh with { MinimumZoom = null }, saved);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"{Root}/{project.Id}/cap")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"{Root}/{Guid.NewGuid()}/cap")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(Root,
            new LithophaneCreateRequest(file, key, s with { PictureScale = 0.8 }))).StatusCode);
        if (internalFit)
            Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(Root,
                new LithophaneCreateRequest(file, key, s with { PrintBrim = !brim }))).StatusCode);
        string role;
        using (var scope = f.Services.CreateScope())
            role = (await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.SingleAsync(u => u.Id == ownerId)).RoleKey;
        await f.SetRolePermissionsRawAsync(role, Permissions.LaboratoryAccess);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync($"{Root}/{project.Id}/cap")).StatusCode);
    }

    [Fact]
    public async Task Every_Surface_Is_Owner_Private_Including_Batch_Status_And_Source_Selection()
    {
        using var f = Factory(); var (_, owner) = await f.CreateAuthenticatedClientAsync();
        var file = await Upload(owner); var project = await Create(owner, file);
        var (_, other) = await f.CreateAuthenticatedClientAsync("other@example.com");
        foreach (var suffix in new[] { "", "/preview", "/download" })
            Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"{Root}/{project.Id}{suffix}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"{Root}/{project.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync($"{Root}/{project.Id}/cancel", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync($"{Root}/preview", new LithophanePreviewRequest(file, Fast))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync(Root, new LithophaneCreateRequest(file, Guid.NewGuid(), Fast))).StatusCode);
        var batch = await other.PostAsJsonAsync($"{Root}/statuses", new { ids = new[] { project.Id } });
        Assert.Empty((await batch.Content.ReadFromJsonAsync<List<LithophaneSummary>>())!);
        Assert.Empty((await other.GetFromJsonAsync<LithophanePage>(Root))!.Items);
    }

    [Fact]
    public async Task Both_Permissions_Are_Required_And_Worker_Rechecks_Revocation_Between_Slices()
    {
        using var f = Factory(sliced: true);
        using var anonymous = f.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Root)).StatusCode);
        var (ownerId, c) = await f.CreatePermissionClientAsync("lab@example.com", Permissions.LaboratoryAccess, Permissions.LaboratoryLithophanes);
        var file = await Upload(c); var project = await Create(c, file);
        await Advance(f, project.Id, 1);
        string roleKey;
        // The user DTO's role is the role key; write malformed permission shapes
        // directly to prove the composite still holds even against stale data.
        using (var scope = f.Services.CreateScope())
            roleKey = (await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.SingleAsync(x => x.Id == ownerId)).RoleKey;
        await f.SetRolePermissionsRawAsync(roleKey, Permissions.LaboratoryLithophanes);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync(Root)).StatusCode);
        await Advance(f, project.Id, 2);
        using (var scope = f.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var job = await db.BackgroundJobs.SingleAsync(x => x.Type == JobTypes.LithophaneGenerate);
            Assert.Equal(JobStatuses.Cancelled, job.Status);
            Assert.Null(job.LastErrorCode);
            Assert.Null((await db.LithophaneProjects.SingleAsync()).ArtifactStorageKey);
        }
        await f.SetRolePermissionsRawAsync(roleKey, Permissions.LaboratoryAccess);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.PostAsJsonAsync($"{Root}/preview", new LithophanePreviewRequest(file, Fast))).StatusCode);
    }

    [Fact]
    public async Task Cancellation_Is_Terminal_And_Deletion_Releases_Only_Unshared_Artifacts()
    {
        using var f = Factory(sliced: true); var (_, c) = await f.CreateAuthenticatedClientAsync();
        var file = await Upload(c); var cancelled = await Create(c, file);
        await Advance(f, cancelled.Id, 1);
        (await c.PostAsync($"{Root}/{cancelled.Id}/cancel", null)).EnsureSuccessStatusCode();
        Assert.Equal("cancelled", (await Finish(f, c, cancelled.Id)).Status);
        var first = await Create(c, file); var second = await Create(c, file);
        Assert.Equal("ready", (await Finish(f, c, first.Id)).Status);
        Assert.Equal("ready", (await Finish(f, c, second.Id)).Status);
        using (var scope = f.Services.CreateScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<StorageReconciliationService>();
            var result = await service.RunAsync(new() { DryRun = false, DeleteOrphans = true, MinimumOrphanAge = TimeSpan.Zero });
            Assert.True(result.ProtectedNonBlobObjects > 0);
        }
        (await c.DeleteAsync($"{Root}/{first.Id}")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync($"{Root}/{first.Id}/download")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync($"{Root}/{second.Id}/download")).StatusCode);
        (await c.DeleteAsync($"{Root}/{second.Id}")).EnsureSuccessStatusCode();
        (await c.DeleteAsync($"{Root}/{cancelled.Id}")).EnsureSuccessStatusCode();
        using (var scope = f.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Empty(await db.LithophaneProjects.ToListAsync()); Assert.Empty(await db.LithophaneStrips.ToListAsync());
        }
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync($"/api/files/{file}/content")).StatusCode);
    }

    [Fact]
    public async Task A_Deleted_Source_Cancels_Before_Preprocessing_And_A_Source_Purge_Is_Not_Pinned()
    {
        using var f = Factory(); var (_, c) = await f.CreateAuthenticatedClientAsync();
        var file = await Upload(c); var key = Guid.NewGuid(); var project = await Create(c, file, key);
        (await c.DeleteAsync($"/api/files/{file}")).EnsureSuccessStatusCode();
        Assert.Equal("cancelled", (await Finish(f, c, project.Id)).Status);
        var rejected = await c.PostAsJsonAsync(Root, new LithophaneCreateRequest(file, Guid.NewGuid(), Fast));
        Assert.Equal(HttpStatusCode.NotFound, rejected.StatusCode);
        (await c.DeleteAsync($"/api/trash/files/{file}")).EnsureSuccessStatusCode();
        using (var scope = f.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Null((await db.LithophaneProjects.SingleAsync()).FileItemId);
        }
        // A retried request (lost response) stays idempotent after the purge,
        // and the purged source still distinguishes a different request.
        Assert.Equal(project.Id, (await Create(c, file, key)).Id);
        var other = await Upload(c, "other.png");
        Assert.Equal(HttpStatusCode.Conflict,
            (await c.PostAsJsonAsync(Root, new LithophaneCreateRequest(other, key, Fast))).StatusCode);
    }

    [Fact]
    public async Task Bad_Settings_NonImages_And_Overlarge_Batches_Are_Rejected()
    {
        using var f = Factory(); var (_, c) = await f.CreateAuthenticatedClientAsync();
        var file = await Upload(c);
        foreach (var bad in new[] { Fast with { DiameterMm = 0 }, Fast with { ResolutionMm = 0 },
            Fast with { MaxThicknessMm = 0.5 }, Fast with { DiameterMm = 200, ResolutionMm = 0.15 } })
            Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync(Root, new LithophaneCreateRequest(file, Guid.NewGuid(), bad))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync($"{Root}/statuses", new { ids = Enumerable.Repeat(Guid.NewGuid(), 101) })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync(Root, new { fileItemId = file, requestId = Guid.NewGuid(), settings = (object?)null })).StatusCode);
        using (var form = new MultipartFormDataContent { { new StringContent("not a photograph"), "file", "notes.txt" } })
        {
            var text = await c.PostAsync("/api/files", form); text.EnsureSuccessStatusCode();
            var textId = (await text.Content.ReadFromJsonAsync<FileSummary>())!.Id;
            Assert.Equal(HttpStatusCode.NotFound, (await c.PostAsJsonAsync(Root,
                new LithophaneCreateRequest(textId, Guid.NewGuid(), Fast))).StatusCode);
        }
        using var scope = f.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var source = await db.FileItems.SingleAsync(x => x.Id == file);
        source.SizeBytes = 65 * 1024 * 1024; await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await c.PostAsJsonAsync(Root, new LithophaneCreateRequest(file, Guid.NewGuid(), Fast))).StatusCode);
    }

    [Fact]
    public async Task History_Is_Keyset_Paged_And_Creation_Has_A_PerOwner_Hard_Limit()
    {
        using var f = Factory(); var (owner, c) = await f.CreateAuthenticatedClientAsync();
        var file = await Upload(c);
        using (var scope = f.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var now = DateTime.UtcNow;
            for (var i = 0; i < LithophaneService.MaxProjectsPerOwner; i++)
                db.LithophaneProjects.Add(new LithophaneProject
                {
                    Id = Guid.NewGuid(), OwnerUserId = owner, RequestId = Guid.NewGuid(), FileItemId = file,
                    JobId = Guid.NewGuid(), Name = $"photo {i}", SettingsJson = JsonSerializer.Serialize(Fast),
                    CreatedAt = now.AddSeconds(-i),
                });
            await db.SaveChangesAsync();
        }
        var ids = new HashSet<Guid>(); Guid? cursor = null;
        do
        {
            var page = (await c.GetFromJsonAsync<LithophanePage>(Root + (cursor is null ? "" : $"?cursor={cursor}")))!;
            Assert.InRange(page.Items.Count, 1, 20);
            Assert.All(page.Items, x => Assert.True(ids.Add(x.Id)));
            cursor = page.NextCursor;
        } while (cursor is not null);
        Assert.Equal(LithophaneService.MaxProjectsPerOwner, ids.Count);
        var response = await c.PostAsJsonAsync(Root, new LithophaneCreateRequest(file, Guid.NewGuid(), Fast));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("project_limit", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public void Api_And_Cli_Use_One_Handler_And_Service_Registration()
    {
        var services = new ServiceCollection(); services.AddNubArcaLithophanes(); services.AddNubArcaJobHandlers();
        Assert.Single(services, x => x.ImplementationType == typeof(LithophaneGenerateJobHandler));
        Assert.Single(services, x => x.ServiceType == typeof(LithophaneService));
    }

    private sealed record QueueResult(List<Guid> Added, List<QueueSkip> Skipped);
    private sealed record QueueSkip(Guid ItemId, string Reason);
    private static async Task<QueueResult> Send(HttpClient c, params Guid[] ids)
    {
        var r = await c.PostAsJsonAsync($"{Root}/queue", new { fileItemIds = ids });
        r.EnsureSuccessStatusCode();
        return (await r.Content.ReadFromJsonAsync<QueueResult>())!;
    }
    private static async Task<List<LithophaneQueueEntry>> Waiting(HttpClient c) =>
        (await c.GetFromJsonAsync<List<LithophaneQueueEntry>>($"{Root}/queue"))!;

    [Fact]
    public async Task Photos_Sent_From_The_Library_Wait_In_Order_Until_Used_Or_Removed()
    {
        using var f = Factory(); var (_, c) = await f.CreateAuthenticatedClientAsync();
        var first = await Upload(c, "first.png"); var second = await Upload(c, "second.png"); var third = await Upload(c, "third.png");
        using var form = new MultipartFormDataContent { { new StringContent("not a photograph"), "file", "notes.txt" } };
        var text = await c.PostAsync("/api/files", form); text.EnsureSuccessStatusCode();
        var textId = (await text.Content.ReadFromJsonAsync<FileSummary>())!.Id;

        var sent = await Send(c, second, first, textId, Guid.NewGuid());
        Assert.Equal([second, first], sent.Added);
        Assert.Equal(["not_a_photo", "not_a_photo"], sent.Skipped.Select(x => x.Reason));
        // Sending again is harmless and keeps the original order.
        Assert.Equal([first, third], (await Send(c, first, third)).Added);
        var waiting = await Waiting(c);
        Assert.Equal([second, first, third], waiting.Select(x => x.FileItemId));
        Assert.Equal("second.png", waiting[0].Name);
        Assert.Equal($"/api/files/{second}/thumbnail?size=small", waiting[0].ThumbnailUrl);
        var raw = await c.GetStringAsync($"{Root}/queue");
        foreach (var forbidden in new[] { "storageKey", "blobObjectId", "sha256", "/storage/", "/content" })
            Assert.DoesNotContain(forbidden, raw, StringComparison.OrdinalIgnoreCase);

        // Using a waiting photo ends its wait; removing one ends only that one.
        await Create(c, first);
        Assert.Equal([second, third], (await Waiting(c)).Select(x => x.FileItemId));
        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"{Root}/queue/{third}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.DeleteAsync($"{Root}/queue/{third}")).StatusCode);
        // A trashed photo drops out of view; its purge removes the reference.
        (await c.DeleteAsync($"/api/files/{second}")).EnsureSuccessStatusCode();
        Assert.Empty(await Waiting(c));
        (await c.DeleteAsync($"/api/trash/files/{second}")).EnsureSuccessStatusCode();
        using var scope = f.Services.CreateScope();
        Assert.Empty(await scope.ServiceProvider.GetRequiredService<AppDbContext>().LithophaneQueueItems.ToListAsync());
    }

    [Fact]
    public async Task The_Waiting_List_Is_Owner_Private_Bounded_And_Needs_Both_Permissions()
    {
        using var f = Factory(); var (_, owner) = await f.CreateAuthenticatedClientAsync();
        var (_, other) = await f.CreateAuthenticatedClientAsync("other@example.com");
        var file = await Upload(owner);
        Assert.Equal("not_a_photo", (await Send(other, file)).Skipped.Single().Reason);
        await Send(owner, file);
        Assert.Empty(await Waiting(other));
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"{Root}/queue/{file}")).StatusCode);
        Assert.Single(await Waiting(owner));
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync($"{Root}/queue", new { fileItemIds = Array.Empty<Guid>() })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync($"{Root}/queue",
            new { fileItemIds = Enumerable.Range(0, LithophaneService.MaxQueueItems + 1).Select(_ => Guid.NewGuid()) })).StatusCode);

        var (_, plain) = await f.CreatePermissionClientAsync("plain@example.com", Permissions.LaboratoryAccess);
        Assert.Equal(HttpStatusCode.Forbidden, (await plain.GetAsync($"{Root}/queue")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await plain.PostAsJsonAsync($"{Root}/queue", new { fileItemIds = new[] { file } })).StatusCode);
    }
}
