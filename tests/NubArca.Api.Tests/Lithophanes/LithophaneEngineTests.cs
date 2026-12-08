using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NubArca.Api.Data;
using NubArca.Api.Domain;
using NubArca.Api.Files;
using NubArca.Api.Jobs;
using NubArca.Api.Lithophanes;
using NubArca.Api.Storage;
using NubArca.Api.Tests.Endpoints;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace NubArca.Api.Tests.Lithophanes;

// Engine identity: checkpoints of one engine are never joined with another's,
// legacy STLs keep their own bytes and numbers, and any change to what the
// engine draws must come with a new engine number.
public sealed class LithophaneEngineTests
{
    private static readonly LithophaneSettings Fast = new() { DiameterMm = 40, OpeningMm = 10, ResolutionMm = 1 };
    private const string Root = "/api/lithophanes";

    // ---- the engine fingerprint ------------------------------------------------

    // One configuration per feature whose geometry or map has changed under a
    // single engine number before: soft finish, collar-free plug tube (joint,
    // inner ring, brim), collar, hanging sphere with its cap, the photo-centred
    // projection, external relief and alpha coverage.
    private static readonly (string Name, LithophaneSettings Settings)[] Configurations =
    [
        ("plain", Fast),
        ("collar", Fast with { BaseCollar = true }),
        ("soft", Fast with { ExternalRelief = true, BackgroundTextureHeightMm = 0.3, BackgroundTextureGrainMm = 1.5, BackgroundThicknessMm = 1 }),
        ("tube", Fast with { BaseFitLengthMm = 6, BaseFitWallMm = 1.2, PrintBrim = true }),
        ("tube-collar", Fast with { BaseCollar = true, BaseFitLengthMm = 6, BaseFitWallMm = 1.2 }),
        ("hanging", Fast with { Hanging = true, InternalFit = true, PrintBrim = true, ExternalRelief = true,
            OpeningMm = 20, BackgroundThicknessMm = 0.8, FrameAspect = 1, PictureScale = 0.7, Zoom = 2 }),
        ("raised", Fast with { FrameAspect = 1.3, PictureScale = 0.7, PhotoLatitudeDegrees = 25 }),
        ("alpha", Fast with { UseSourceAlpha = true, ExternalRelief = true }),
    ];

    // Raise LithophaneEngine.Current (and, for a map change, MapCompatibleSince)
    // whenever this changes, then pin the new value here.
    private const string PinnedEngine = LithophaneEngineFingerprint;
    private const string LithophaneEngineFingerprint =
        "2:3AAB037300F144FE3E6D32A6D3B2CDC80FFC3629261D7E2E37FE0150849290D3";

    internal static string Fingerprint()
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var photo = new Image<Rgba32>(48, 32);
        for (var y = 0; y < photo.Height; y++)
            for (var x = 0; x < photo.Width; x++)
                photo[x, y] = new Rgba32((byte)(x * 5), (byte)(y * 7), (byte)((x + y) * 3), (byte)(x < 6 ? 0 : 255));
        foreach (var (name, settings) in Configurations)
        {
            Assert.True(settings.IsValid(), name);
            using var map = LithophaneImage.CreateMap(photo, settings);
            using var stl = new MemoryStream();
            var grid = new LithophaneGrid(settings);
            LithophaneMesh.WriteHeader(stl, grid);
            LithophaneMesh.WriteStrip(stl, settings, map, 0, grid.Rows);
            hash.AppendData(System.Text.Encoding.UTF8.GetBytes(name));
            hash.AppendData(stl.ToArray());
            if (settings.Hanging)
            {
                using var cap = new MemoryStream();
                LithophaneCap.Write(cap, settings);
                hash.AppendData(cap.ToArray());
            }
        }
        return $"{LithophaneEngine.Current}:{Convert.ToHexString(hash.GetHashAndReset())}";
    }

    [Fact]
    public void What_The_Engine_Draws_Is_Pinned_To_Its_Number()
    {
        Assert.True(Fingerprint() == PinnedEngine,
            "The lithophane engine now draws different bytes. Raise LithophaneEngine.Current (and "
            + "MapCompatibleSince if the pixel map changed), then pin the new fingerprint: "
            + Fingerprint());
    }

    [Fact]
    public void A_New_Stl_Names_Its_Engine_In_The_Header()
    {
        using var stl = new MemoryStream();
        LithophaneMesh.WriteHeader(stl, new LithophaneGrid(Fast));
        var header = System.Text.Encoding.ASCII.GetString(stl.ToArray(), 0, 80).TrimEnd('\0');
        Assert.Equal($"NubArca spherical lithophane engine {LithophaneEngine.Current}; millimetres", header);
        Assert.True(LithophaneEngine.Current > LithophaneEngine.Legacy);
        Assert.False(LithophaneEngine.MapReusable(LithophaneEngine.Legacy));
        Assert.True(LithophaneEngine.MapReusable(LithophaneEngine.Current));
    }

    [Fact]
    public async Task Stl_Numbers_Come_From_A_Well_Formed_Header_Only()
    {
        using var good = new MemoryStream();
        var grid = new LithophaneGrid(Fast);
        using (var photo = new Image<Rgba32>(16, 16, new Rgba32(90, 90, 90)))
        using (var map = LithophaneImage.CreateMap(photo, Fast))
        {
            LithophaneMesh.WriteHeader(good, grid); LithophaneMesh.WriteStrip(good, Fast, map, 0, grid.Rows);
        }
        good.Position = 0;
        Assert.Equal((grid.StlBytes, grid.TriangleCount), await LithophaneService.ReadStlNumbersAsync(good, default));
        Assert.Null(await LithophaneService.ReadStlNumbersAsync(new MemoryStream(new byte[40]), default));
        var lying = good.ToArray()[..^50];
        Assert.Null(await LithophaneService.ReadStlNumbersAsync(new MemoryStream(lying), default));
    }

    // ---- upgrades across a running job ------------------------------------------

    private static SqliteWebApplicationFactory Factory()
    {
        var f = new SqliteWebApplicationFactory(new Dictionary<string, string?> { ["Jobs:MaintenanceSliceItemBudget"] = "1" });
        f.EnsureDatabaseCreated(); return f;
    }

    private static async Task<Guid> Upload(HttpClient client)
    {
        using var image = new Image<Rgba32>(64, 40, new Rgba32(110, 70, 160));
        using var bytes = new MemoryStream(); await image.SaveAsPngAsync(bytes);
        using var part = new ByteArrayContent(bytes.ToArray());
        part.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        using var form = new MultipartFormDataContent { { part, "file", "portrait.png" } };
        var response = await client.PostAsync("/api/files", form); response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<FileSummary>())!.Id;
    }

    private static async Task<LithophaneSummary> Create(HttpClient c, Guid file, LithophaneSettings s)
    {
        var r = await c.PostAsJsonAsync(Root, new LithophaneCreateRequest(file, Guid.NewGuid(), s));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<LithophaneSummary>())!;
    }

    private static async Task Step(SqliteWebApplicationFactory f)
    {
        using var scope = f.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<JobProcessor>().ProcessAvailableAsync(1);
    }

    private static async Task UntilStrips(SqliteWebApplicationFactory f, Guid id, int count)
    {
        for (var i = 0; i < 60; i++)
        {
            using (var scope = f.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                if (await db.LithophaneStrips.CountAsync(x => x.ProjectId == id) >= count) return;
            }
            await Step(f);
        }
        Assert.Fail("The job did not write the expected checkpoints.");
    }

    private static async Task<LithophaneSummary> Finish(SqliteWebApplicationFactory f, HttpClient c, Guid id)
    {
        for (var i = 0; i < 200; i++)
        {
            var result = await c.GetFromJsonAsync<LithophaneSummary>($"{Root}/{id}");
            if (result!.Status is "ready" or "failed" or "cancelled") return result;
            await Step(f);
        }
        throw new Exception("Lithophane did not finish within bounded test slices.");
    }

    private static byte[] Expected(LithophaneSettings s)
    {
        using var photo = new Image<Rgba32>(64, 40, new Rgba32(110, 70, 160));
        using var map = LithophaneImage.CreateMap(photo, s);
        using var expected = new MemoryStream(); var grid = new LithophaneGrid(s);
        LithophaneMesh.WriteHeader(expected, grid); LithophaneMesh.WriteStrip(expected, s, map, 0, grid.Rows);
        return expected.ToArray();
    }

    [Fact]
    public async Task A_Job_Resumed_After_The_Upgrade_Never_Joins_Legacy_Checkpoints()
    {
        using var f = Factory();
        var (_, c) = await f.CreateAuthenticatedClientAsync();
        var file = await Upload(c);
        var s = Fast with { BaseFitLengthMm = 6, BaseFitWallMm = 1.2 };
        var project = await Create(c, file, s);
        Assert.Equal(LithophaneEngine.Current, project.EngineVersion);
        await UntilStrips(f, project.Id, 2);
        string legacyMap, poison;
        using (var scope = f.Services.CreateScope())
        {
            // The state an older worker left: map and strips of the legacy
            // engine. One strip is pointed at other bytes, so assembling it
            // would visibly corrupt the STL.
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var p = await db.LithophaneProjects.SingleAsync(x => x.Id == project.Id);
            legacyMap = p.PixelMapStorageKey!;
            var strips = await db.LithophaneStrips.Where(x => x.ProjectId == p.Id).OrderBy(x => x.FirstRow).ToListAsync();
            poison = strips[1].StorageKey;
            await db.LithophaneProjects.Where(x => x.Id == p.Id).ExecuteUpdateAsync(x => x
                .SetProperty(v => v.EngineVersion, LithophaneEngine.Legacy)
                .SetProperty(v => v.PixelMapEngineVersion, LithophaneEngine.Legacy));
            await db.LithophaneStrips.Where(x => x.ProjectId == p.Id).ExecuteUpdateAsync(x => x
                .SetProperty(v => v.EngineVersion, LithophaneEngine.Legacy));
            await db.LithophaneStrips.Where(x => x.ProjectId == p.Id && x.FirstRow == strips[0].FirstRow)
                .ExecuteUpdateAsync(x => x.SetProperty(v => v.StorageKey, poison));
        }
        var ready = await Finish(f, c, project.Id);
        Assert.Equal("ready", ready.Status);
        Assert.Equal(LithophaneEngine.Current, ready.EngineVersion);
        Assert.True(ready.CurrentEngine);
        Assert.Equal(Expected(s), await c.GetByteArrayAsync($"{Root}/{project.Id}/download"));
        using (var scope = f.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var p = await db.LithophaneProjects.SingleAsync(x => x.Id == project.Id);
            // The legacy map was redrawn (same content-addressed bytes here,
            // because nothing in this photo's map changed), and stamped.
            Assert.Equal(LithophaneEngine.Current, p.PixelMapEngineVersion);
            Assert.Equal(legacyMap, p.PixelMapStorageKey);
            Assert.Equal(new LithophaneGrid(s).StlBytes, p.ArtifactSizeBytes);
            Assert.Empty(await db.LithophaneStrips.Where(x => x.ProjectId == p.Id).ToListAsync());
            var audit = await scope.ServiceProvider.GetRequiredService<StorageReconciliationService>()
                .RunAsync(new() { DryRun = true, DeleteOrphans = false, MinimumOrphanAge = TimeSpan.Zero });
            Assert.Equal(0, audit.OrphanPhysicalObjects);
        }
    }

    [Fact]
    public async Task A_Legacy_Strip_Written_During_The_Upgrade_Resets_The_Current_Checkpoints()
    {
        using var f = Factory();
        var (_, c) = await f.CreateAuthenticatedClientAsync();
        var file = await Upload(c);
        var project = await Create(c, file, Fast);
        await UntilStrips(f, project.Id, 2);
        using (var scope = f.Services.CreateScope())
        {
            // An older binary, still finishing its slice, appends one strip:
            // it knows nothing of engines, so the column default marks it legacy.
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var last = await db.LithophaneStrips.Where(x => x.ProjectId == project.Id)
                .OrderByDescending(x => x.FirstRow).FirstAsync();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO lithophane_strips ("ProjectId", "FirstRow", "EndRow", "StorageKey")
                VALUES ({project.Id}, {last.EndRow}, {last.EndRow + LithophaneService.StripRows}, {last.StorageKey})
                """);
            Assert.Equal(LithophaneEngine.Legacy, (await db.LithophaneStrips.AsNoTracking()
                .SingleAsync(x => x.ProjectId == project.Id && x.FirstRow == last.EndRow)).EngineVersion);
        }
        var ready = await Finish(f, c, project.Id);
        Assert.Equal("ready", ready.Status);
        Assert.Equal(Expected(Fast), await c.GetByteArrayAsync($"{Root}/{project.Id}/download"));
    }

    [Fact]
    public async Task A_Legacy_Stl_Keeps_Its_Bytes_And_Reports_Its_Own_Numbers()
    {
        using var f = Factory();
        var (_, c) = await f.CreateAuthenticatedClientAsync();
        var file = await Upload(c);
        var project = await Create(c, file, Fast);
        Assert.Equal("ready", (await Finish(f, c, project.Id)).Status);
        var bytes = await c.GetByteArrayAsync($"{Root}/{project.Id}/download");
        var changed = Fast with { ResolutionMm = 0.8 };
        using (var scope = f.Services.CreateScope())
        {
            // A project from before engine numbers: no recorded numbers, and
            // today's engine would draw a different mesh for its settings
            // (simulated by settings whose estimate differs from the file).
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.LithophaneProjects.Where(x => x.Id == project.Id).ExecuteUpdateAsync(x => x
                .SetProperty(v => v.EngineVersion, LithophaneEngine.Legacy)
                .SetProperty(v => v.PixelMapEngineVersion, LithophaneEngine.Legacy)
                .SetProperty(v => v.SettingsJson, System.Text.Json.JsonSerializer.Serialize(changed, (System.Text.Json.JsonSerializerOptions?)null))
                .SetProperty(v => v.ArtifactSizeBytes, (long?)null)
                .SetProperty(v => v.ArtifactTriangleCount, (int?)null));
        }
        Assert.NotEqual(new LithophaneGrid(changed).StlBytes, bytes.Length);
        var listed = (await c.GetFromJsonAsync<LithophanePage>(Root))!.Items.Single();
        Assert.Equal("ready", listed.Status);
        Assert.Equal(bytes.Length, listed.SizeBytes);
        Assert.Equal((bytes.Length - 84) / 50, listed.TriangleCount);
        Assert.Equal(LithophaneEngine.Legacy, listed.EngineVersion);
        Assert.False(listed.CurrentEngine);
        var preview = (await c.GetFromJsonAsync<LithophanePreview>($"{Root}/{project.Id}/preview"))!;
        Assert.True(preview.Approximate);
        Assert.Equal(bytes.Length, preview.SizeBytes);
        // A retried job does not touch a published STL, whatever its engine.
        using (var scope = f.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var p = await db.LithophaneProjects.AsNoTracking().SingleAsync(x => x.Id == project.Id);
            Assert.Equal(bytes.Length, p.ArtifactSizeBytes); // read once, then kept
            await db.BackgroundJobs.Where(x => x.Id == p.JobId).ExecuteUpdateAsync(x => x
                .SetProperty(j => j.Status, JobStatuses.Queued));
        }
        await Step(f);
        Assert.Equal(bytes, await c.GetByteArrayAsync($"{Root}/{project.Id}/download"));
        // Its configuration can still start a new project, on today's engine.
        var again = await Create(c, file, changed);
        Assert.Equal(LithophaneEngine.Current, again.EngineVersion);
    }

    [Fact]
    public async Task A_Project_Of_A_Newer_Engine_Is_Not_Drawn_By_Older_Code()
    {
        using var f = Factory();
        var (_, c) = await f.CreateAuthenticatedClientAsync();
        var file = await Upload(c);
        var project = await Create(c, file, Fast);
        using (var scope = f.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.LithophaneProjects.Where(x => x.Id == project.Id).ExecuteUpdateAsync(x => x
                .SetProperty(v => v.EngineVersion, LithophaneEngine.Current + 1));
        }
        for (var i = 0; i < 10; i++) await Step(f);
        using var check = f.Services.CreateScope();
        var checkDb = check.ServiceProvider.GetRequiredService<AppDbContext>();
        var p = await checkDb.LithophaneProjects.AsNoTracking().SingleAsync(x => x.Id == project.Id);
        // Refused before anything is drawn: no map, no strip, no STL, and the
        // engine number is not rewritten downwards.
        Assert.Null(p.PixelMapStorageKey);
        Assert.Null(p.ArtifactStorageKey);
        Assert.Equal(LithophaneEngine.Current + 1, p.EngineVersion);
        Assert.False(await checkDb.LithophaneStrips.AnyAsync(x => x.ProjectId == project.Id));
        Assert.False((await c.GetFromJsonAsync<LithophaneSummary>($"{Root}/{project.Id}"))!.DownloadReady);
    }
}
