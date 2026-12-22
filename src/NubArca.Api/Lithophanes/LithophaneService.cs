using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NubArca.Api.Access;
using NubArca.Api.Data;
using NubArca.Api.Domain;
using NubArca.Api.Files;
using NubArca.Api.Jobs;
using NubArca.Api.PhotoExport;
using NubArca.Api.Print;
using NubArca.Api.Storage;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace NubArca.Api.Lithophanes;

// The memory-heavy original decode is bounded independently of worker slots.
// One gate per process; HEIC additionally uses OriginalImageReader's own gate.
public sealed class LithophaneDecodeGate : IDisposable
{
    internal SemaphoreSlim Semaphore { get; } = new(1, 1);
    public void Dispose() => Semaphore.Dispose();
}

public sealed class LithophaneService(AppDbContext db, IJobQueue jobs, IDerivedBlobStorage artifacts,
    IOriginalImageReader originals, IUserPermissionService permissions, TimeProvider clock,
    LithophaneDecodeGate gate, ILogger<LithophaneService> logger)
{
    public const int StripRows = 16;
    public const int MaxProjectsPerOwner = 100;
    public const int MaxQueueItems = 200;
    private const long MaxSourceBytes = 64 * 1024 * 1024;
    private const long MaxSourcePixels = 64_000_000;

    // The stored source of a lithophane of words only. A photograph project
    // whose source was purged keeps its real id here, so the two never mix.
    internal static readonly Guid TextOnlySource = Guid.Empty;

    // The history's name for a project without a photograph: its words, on one line.
    private static string TextName(LithophaneSettings s)
    {
        var flat = string.Join(' ', s.Text!.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        return flat.Length <= 255 ? flat : flat[..255];
    }

    private static LithophaneSettings Settings(LithophaneProject p) =>
        JsonSerializer.Deserialize<LithophaneSettings>(p.SettingsJson) ?? throw new LithophaneException("invalid_settings");

    private static void Validate(LithophaneSettings? s)
    {
        if (s is null || !s.IsValid()) throw new LithophaneException("invalid_settings");
    }

    private IQueryable<FileItem> Sources(Guid owner) => PhotoExportEligibility.EligiblePhotos(db, owner);

    internal Task<bool> CancellationRequestedAsync(Guid jobId, CancellationToken ct) =>
        db.BackgroundJobs.AsNoTracking().AnyAsync(x => x.Id == jobId && x.CancellationRequested, ct);

    public async Task<LithophaneSummary> CreateAsync(Guid owner, LithophaneCreateRequest request, CancellationToken ct)
    {
        Validate(request.Settings);
        if (request.RequestId == Guid.Empty || request.FileItemId == Guid.Empty) throw new LithophaneException("invalid_request");
        // Words only: no photograph, so the words are the whole picture.
        var textOnly = request.FileItemId is null;
        if (textOnly && !request.Settings.HasText) throw new LithophaneException("invalid_request");
        var sourceId = request.FileItemId ?? TextOnlySource;
        var id = await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await TreeMutationLock.AcquireAsync(db, owner, ct);
            var json = JsonSerializer.Serialize(request.Settings);
            var existing = await db.LithophaneProjects.AsNoTracking()
                .SingleOrDefaultAsync(x => x.OwnerUserId == owner && x.RequestId == request.RequestId, ct);
            if (existing is not null)
            {
                if (existing.SourceFileItemId != sourceId || existing.SettingsJson != json)
                    throw new LithophaneException("request_conflict", 409);
                return existing.Id;
            }
            var source = textOnly ? null : await Sources(owner).SingleOrDefaultAsync(x => x.Id == sourceId, ct);
            if (!textOnly && source is null) throw new LithophaneException("source_unavailable", 404);
            if (source?.SizeBytes > MaxSourceBytes) throw new LithophaneException("image_too_large", 413);
            if (await db.LithophaneProjects.CountAsync(x => x.OwnerUserId == owner, ct) >= MaxProjectsPerOwner)
                throw new LithophaneException("project_limit", 409);
            var project = new LithophaneProject
            {
                Id = Guid.NewGuid(), OwnerUserId = owner, RequestId = request.RequestId,
                FileItemId = source?.Id, SourceFileItemId = sourceId, Name = source?.Name ?? TextName(request.Settings),
                SettingsJson = json, CreatedAt = clock.GetUtcNow().UtcDateTime,
                EngineVersion = LithophaneEngine.Current, PixelMapEngineVersion = LithophaneEngine.Current,
            };
            var job = await jobs.EnqueueAsync(JobTypes.LithophaneGenerate, new LithophaneJobPayload(project.Id), cancellationToken: ct);
            project.JobId = job.Id;
            db.LithophaneProjects.Add(project);
            // The photograph was waiting for exactly this: using it ends the wait.
            if (source is not null)
                await db.LithophaneQueueItems.Where(x => x.OwnerUserId == owner && x.FileItemId == source.Id)
                    .ExecuteDeleteAsync(ct);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return project.Id;
        });
        return (await GetAsync(owner, id, ct))!;
    }

    // The photographs the owner sent here from the gallery, a list or an album,
    // oldest first. Only what is still an eligible photo of theirs is shown, so
    // a trashed or excluded source quietly drops out without a cleanup pass.
    public async Task<IReadOnlyList<LithophaneQueueEntry>> ListQueueAsync(Guid owner, CancellationToken ct)
    {
        var rows = await (from q in db.LithophaneQueueItems.AsNoTracking()
                          join f in Sources(owner) on q.FileItemId equals f.Id
                          where q.OwnerUserId == owner
                          orderby q.AddedAt, q.FileItemId
                          select new { f.Id, f.Name, q.AddedAt }).Take(MaxQueueItems).ToListAsync(ct);
        return rows.Select(x => new LithophaneQueueEntry(x.Id, x.Name, $"/api/files/{x.Id}/thumbnail?size=small", x.AddedAt)).ToList();
    }

    // Idempotent: a photograph already waiting counts as added and keeps its place.
    public async Task<LithophaneQueueResult> AddToQueueAsync(Guid owner, IReadOnlyList<Guid>? fileItemIds, CancellationToken ct)
    {
        var ids = (fileItemIds ?? []).Where(x => x != Guid.Empty).Distinct().ToList();
        if (ids.Count == 0) throw new LithophaneException("no_items");
        if (ids.Count > MaxQueueItems) throw new LithophaneException("batch_limit_exceeded");
        return await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            // Serialized per owner, so two concurrent adds cannot both take the last slot.
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await TreeMutationLock.AcquireAsync(db, owner, ct);
            var eligible = await Sources(owner).Where(x => ids.Contains(x.Id))
                .Select(x => new { x.Id, x.SizeBytes }).ToDictionaryAsync(x => x.Id, x => x.SizeBytes, ct);
            var queued = (await db.LithophaneQueueItems.AsNoTracking().Where(x => x.OwnerUserId == owner)
                .Select(x => x.FileItemId).ToListAsync(ct)).ToHashSet();
            // Only what ListQueueAsync shows counts towards the limit: a trashed
            // or vaulted photo keeps its place for a restore, never a slot.
            var visible = await (from q in db.LithophaneQueueItems
                                 join f in Sources(owner) on q.FileItemId equals f.Id
                                 where q.OwnerUserId == owner
                                 select q.FileItemId).CountAsync(ct);
            var added = new List<Guid>();
            var skipped = new List<LithophaneQueueSkip>();
            var now = clock.GetUtcNow().UtcDateTime;
            foreach (var id in ids)
            {
                if (!eligible.TryGetValue(id, out var size)) { skipped.Add(new(id, "not_a_photo")); continue; }
                if (queued.Contains(id)) { added.Add(id); continue; }
                if (size > MaxSourceBytes) { skipped.Add(new(id, "image_too_large")); continue; }
                if (visible >= MaxQueueItems) { skipped.Add(new(id, "queue_full")); continue; }
                // Distinct ticks keep the selection order on databases that sort ties by key.
                db.LithophaneQueueItems.Add(new LithophaneQueueItem { OwnerUserId = owner, FileItemId = id, AddedAt = now.AddTicks(added.Count) });
                queued.Add(id); added.Add(id); visible++;
            }
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return new LithophaneQueueResult(added, skipped);
        });
    }

    public async Task<bool> RemoveFromQueueAsync(Guid owner, Guid fileItemId, CancellationToken ct) =>
        await db.LithophaneQueueItems.Where(x => x.OwnerUserId == owner && x.FileItemId == fileItemId)
            .ExecuteDeleteAsync(ct) > 0;

    public async Task<LithophanePage> ListAsync(Guid owner, Guid? cursor, CancellationToken ct)
    {
        var query = db.LithophaneProjects.AsNoTracking().Where(x => x.OwnerUserId == owner);
        if (cursor is { } after)
        {
            var anchor = await query.SingleOrDefaultAsync(x => x.Id == after, ct);
            if (anchor is null) throw new LithophaneException("invalid_cursor");
            query = query.Where(x => x.CreatedAt < anchor.CreatedAt
                || (x.CreatedAt == anchor.CreatedAt && x.Id.CompareTo(after) < 0));
        }
        var projects = await query.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).Take(21).ToListAsync(ct);
        var summaries = await SummariesAsync(projects.Take(20).ToList(), ct);
        return new(summaries, projects.Count > 20 ? projects[19].Id : null);
    }

    public async Task<IReadOnlyList<LithophaneSummary>> GetStatusesAsync(Guid owner, IReadOnlyList<Guid>? ids, CancellationToken ct)
    {
        if (ids is null || ids.Count > MaxProjectsPerOwner) throw new LithophaneException("invalid_request");
        var projects = await db.LithophaneProjects.AsNoTracking()
            .Where(x => x.OwnerUserId == owner && ids.Contains(x.Id)).ToListAsync(ct);
        return await SummariesAsync(projects, ct);
    }

    public async Task<LithophaneSummary?> GetAsync(Guid owner, Guid id, CancellationToken ct)
    {
        var p = await FindAsync(owner, id, ct);
        return p is null ? null : await SummaryAsync(p, ct);
    }

    private Task<LithophaneProject?> FindAsync(Guid owner, Guid id, CancellationToken ct) =>
        db.LithophaneProjects.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.OwnerUserId == owner, ct);

    private async Task<LithophaneSummary> SummaryAsync(LithophaneProject p, CancellationToken ct)
    {
        return (await SummariesAsync([p], ct))[0];
    }

    private async Task<IReadOnlyList<LithophaneSummary>> SummariesAsync(IReadOnlyList<LithophaneProject> projects, CancellationToken ct)
    {
        var jobIds = projects.Select(x => x.JobId).ToList();
        var ids = projects.Select(x => x.Id).ToList();
        var jobById = await db.BackgroundJobs.AsNoTracking().Where(x => jobIds.Contains(x.Id))
            .Select(x => new { x.Id, x.Status, x.CancellationRequested }).ToDictionaryAsync(x => x.Id, ct);
        var rowsById = await db.LithophaneStrips.Where(x => ids.Contains(x.ProjectId)).GroupBy(x => x.ProjectId)
            .Select(g => new { Id = g.Key, Rows = g.Max(x => x.EndRow) }).ToDictionaryAsync(x => x.Id, x => x.Rows, ct);
        var artifactById = new Dictionary<Guid, (long Size, int Triangles)>();
        foreach (var p in projects.Where(x => x.ArtifactStorageKey is not null))
            if (await ArtifactNumbersAsync(p, ct) is { } numbers) artifactById[p.Id] = numbers;
        return projects.Select(p =>
        {
            jobById.TryGetValue(p.JobId, out var job);
            var status = job?.Status ?? JobStatuses.Cancelled;
            if (job?.CancellationRequested == true && !JobStatuses.IsTerminal(status)) status = "cancelling";
            var ready = status == JobStatuses.Succeeded && p.ArtifactStorageKey is not null;
            if (ready) status = "ready";
            else if (status == JobStatuses.Succeeded) status = JobStatuses.Failed;
            var s = Settings(p); var grid = new LithophaneGrid(s);
            // A ready project has released its strips: every row is done.
            var completed = p.ArtifactStorageKey is not null ? grid.Rows : rowsById.GetValueOrDefault(p.Id);
            // A published STL reports its own numbers, never today's estimate:
            // a legacy engine may have drawn a different mesh for the same settings.
            var (size, triangles) = artifactById.TryGetValue(p.Id, out var real) ? real : (grid.StlBytes, grid.TriangleCount);
            return new LithophaneSummary(p.Id, p.Name, p.FileItemId, s, status, completed,
                grid.Rows, triangles, size, p.CreatedAt, ready, p.EngineVersion,
                CurrentEngine: p.EngineVersion == LithophaneEngine.Current);
        }).ToList();
    }

    // The published STL's size and triangle count, from its own 84-byte header.
    // Recorded at publication; read once and kept for STLs published before.
    private async Task<(long Size, int Triangles)?> ArtifactNumbersAsync(LithophaneProject p, CancellationToken ct)
    {
        if (p.ArtifactSizeBytes is { } known && p.ArtifactTriangleCount is { } count) return (known, count);
        (long Size, int Triangles)? read;
        try
        {
            await using var stream = await artifacts.OpenReadAsync(p.ArtifactStorageKey!, ct);
            read = await ReadStlNumbersAsync(stream, ct);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException or IOException) { return null; }
        if (read is not { } numbers) return null;
        await db.LithophaneProjects.Where(x => x.Id == p.Id && x.ArtifactStorageKey == p.ArtifactStorageKey)
            .ExecuteUpdateAsync(x => x.SetProperty(v => v.ArtifactSizeBytes, numbers.Size)
                .SetProperty(v => v.ArtifactTriangleCount, numbers.Triangles), ct);
        return numbers;
    }

    internal static async Task<(long Size, int Triangles)?> ReadStlNumbersAsync(Stream stream, CancellationToken ct)
    {
        var header = new byte[84];
        var read = 0;
        while (read < header.Length)
        {
            var n = await stream.ReadAsync(header.AsMemory(read), ct);
            if (n == 0) return null;
            read += n;
        }
        var triangles = BitConverter.ToUInt32(header, 80);
        long size;
        if (stream.CanSeek) size = stream.Length;
        else
        {
            size = read;
            var buffer = new byte[65536];
            int n;
            while ((n = await stream.ReadAsync(buffer, ct)) > 0) size += n;
        }
        // A binary STL is its header plus 50 bytes a triangle; anything else is
        // not something this service published.
        if (triangles > int.MaxValue || size != 84 + 50L * triangles) return null;
        return (size, (int)triangles);
    }

    public async Task<bool> CancelAsync(Guid owner, Guid id, CancellationToken ct)
    {
        var p = await FindAsync(owner, id, ct);
        if (p is null) return false;
        await jobs.RequestCancellationAsync(p.JobId, ct);
        return true;
    }

    public async Task<bool> DeleteAsync(Guid owner, Guid id, CancellationToken ct)
    {
        var keys = new List<string>();
        var removed = await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            // Keep the owner row locked while collecting its keys. A strip's
            // FK insert and a worker's map/final update cannot pass this lock
            // and escape the set that is released below.
            if (db.Database.IsNpgsql())
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    SELECT 1 FROM lithophane_projects WHERE "Id" = {id} AND "OwnerUserId" = {owner} FOR UPDATE
                    """, ct);
            var p = await FindAsync(owner, id, ct);
            if (p is null) return false;
            keys = await db.LithophaneStrips.Where(x => x.ProjectId == id).Select(x => x.StorageKey).ToListAsync(ct);
            if (p.PixelMapStorageKey is { } map) keys.Add(map);
            if (p.ArtifactStorageKey is { } stl) keys.Add(stl);
            await jobs.RequestCancellationAsync(p.JobId, ct);
            await db.LithophaneProjects.Where(x => x.Id == id && x.OwnerUserId == owner).ExecuteDeleteAsync(ct);
            await tx.CommitAsync(ct);
            return true;
        });
        if (!removed) return false;
        foreach (var key in keys.Distinct())
        {
            try { await LithophaneArtifacts.DeleteUnownedAsync(db, artifacts, key, ct); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // The ordinary storage reconciler can retry this unowned object.
                logger.LogWarning("Lithophane artifact cleanup deferred ({ExceptionType}).", ex.GetType().Name);
            }
        }
        return true;
    }

    public async Task<Stream?> OpenDownloadAsync(Guid owner, Guid id, CancellationToken ct)
    {
        var p = await FindAsync(owner, id, ct);
        if (p?.ArtifactStorageKey is null || !(await SummaryAsync(p, ct)).DownloadReady) return null;
        try { return await artifacts.OpenReadAsync(p.ArtifactStorageKey, ct); }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { return null; }
    }

    public async Task<LithophanePreview> PreviewAsync(Guid owner, LithophanePreviewRequest request, CancellationToken ct)
    {
        Validate(request.Settings);
        if (request.FileItemId is null)
        {
            if (!request.Settings.HasText) throw new LithophaneException("invalid_request");
            using var words = LithophaneImage.CreateMap(null, request.Settings, ct);
            return await PreviewOfAsync(words, request.Settings, ct);
        }
        var (map, photoAspect) = await ReadMapAsync(owner, request.FileItemId.Value, request.Settings, ct);
        using (map)
        {
            // Below this the photo is already fully visible: a smaller zoom
            // changes the number, not the map. The form shows it after a preview.
            var minimumZoom = request.Settings.Panel is { } panel
                ? PhotoPlacementGeometry.ContainZoom(panel.RotatedAspect(photoAspect), panel.FrameAspect)
                : PhotoPlacementGeometry.ContainZoom(photoAspect, request.Settings.FrameAspect ?? request.Settings.PictureWidthDegrees / request.Settings.PictureHeightDegrees);
            return await PreviewOfAsync(map, request.Settings, ct) with { MinimumZoom = minimumZoom };
        }
    }

    public async Task<LithophanePreview?> SavedPreviewAsync(Guid owner, Guid id, CancellationToken ct)
    {
        var p = await FindAsync(owner, id, ct);
        if (p?.PixelMapStorageKey is null) return null;
        Stream stream;
        try { stream = await artifacts.OpenReadAsync(p.PixelMapStorageKey, ct); }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { return null; }
        await using var streamScope = stream;
        using var map = await Image.LoadAsync<La16>(stream, ct);
        var preview = await PreviewOfAsync(map, Settings(p), ct);
        // The picture is the project's own map; the sphere around it is drawn
        // by today's engine. For a project of another engine that is an
        // approximation, and the preview says so. A published STL's numbers
        // are its own.
        preview = preview with { EngineVersion = p.EngineVersion, Approximate = p.EngineVersion != LithophaneEngine.Current };
        if (p.ArtifactStorageKey is not null && await ArtifactNumbersAsync(p, ct) is { } real)
            preview = preview with { SizeBytes = real.Size, TriangleCount = real.Triangles };
        return preview;
    }

    private static async Task<LithophanePreview> PreviewOfAsync(Image<La16> map, LithophaneSettings s, CancellationToken ct)
    {
        await using var stream = new MemoryStream();
        using (var light = LithophaneImage.Transmission(map, s)) await light.SaveAsPngAsync(stream, ct);
        var grid = new LithophaneGrid(s);
        if (s.Panel is { } panel)
            return new(Convert.ToBase64String(stream.GetBuffer(), 0, (int)stream.Length),
                grid.Columns, grid.Rows, 0, 0, grid.TriangleCount, grid.StlBytes,
                Panel: panel, MinThicknessMm: s.MinThicknessMm, MaxThicknessMm: s.MaxThicknessMm);

        var thinnest = Math.Min(s.MinThicknessMm, s.BackgroundWallMm);
        var thickest = s.ThickestWallMm;
        var baseTransmission = Math.Clamp((thickest - (grid.BaseRadiusMm - s.OpeningMm / 2))
            / (thickest - thinnest), 0, 1);
        return new(Convert.ToBase64String(stream.GetBuffer(), 0, (int)stream.Length), grid.Columns, grid.Rows,
            grid.TopRows, grid.BottomAngle, grid.TriangleCount, grid.StlBytes,
            BaseHeightRatio: grid.BaseHeightMm / grid.Radius, BaseRadiusRatio: grid.PrintFootRadiusMm / grid.Radius,
            BaseTransmission: baseTransmission, Hanging: s.Hanging, ExternalRelief: s.ExternalRelief,
            InnerRadiusRatio: s.InnerRadiusMm / grid.Radius,
            MinWallRatio: thinnest / grid.Radius, MaxWallRatio: thickest / grid.Radius,
            CrownRadiusRatio: s.Hanging ? LithophaneCap.CrownRadiusMm / grid.Radius : 0,
            CapTransmission: (thickest - s.BackgroundWallMm) / (thickest - thinnest),
            FitDepthRatio: s.InternalFit ? LithophaneSettings.FitDepthMm / grid.Radius : 0,
            FitRadiusRatio: s.InternalFit ? s.OpeningMm / 2 / grid.Radius : 0,
            BaseFitLengthRatio: s.HasBaseFit ? s.BaseFitLengthMm!.Value / grid.Radius : 0,
            BaseFitRadiusRatio: s.HasBaseFit ? s.OpeningMm / 2 / grid.Radius : 0);
    }

    public async Task<Stream?> OpenCapDownloadAsync(Guid owner, Guid id, CancellationToken ct)
    {
        var p = await FindAsync(owner, id, ct);
        if (p is null || !(await SummaryAsync(p, ct)).DownloadReady) return null;
        var settings = Settings(p);
        if (!settings.Hanging) return null;
        var result = new MemoryStream();
        try
        {
            LithophaneCap.Write(result, settings, ct);
            result.Position = 0;
            return result;
        }
        catch { result.Dispose(); throw; }
    }

    private async Task<(Image<La16> Map, double PhotoAspect)> ReadMapAsync(Guid owner, Guid fileId, LithophaneSettings s, CancellationToken ct)
    {
        var source = await Sources(owner).SingleOrDefaultAsync(x => x.Id == fileId, ct);
        if (source is null) throw new LithophaneException("source_unavailable", 404);
        if (source.SizeBytes > MaxSourceBytes) throw new LithophaneException("image_too_large", 413);
        await gate.Semaphore.WaitAsync(ct);
        try
        {
            await using var lease = await originals.OpenForPixelsAsync(source.BlobObjectId, ct);
            if (lease is null) throw new LithophaneException("invalid_image");
            var info = await Image.IdentifyAsync(lease.Content, ct);
            if ((long)info.Width * info.Height > MaxSourcePixels) throw new LithophaneException("image_too_large", 413);
            lease.Content.Position = 0;
            using var image = await Image.LoadAsync<Rgba32>(new DecoderOptions
            {
                MaxFrames = 1, TargetSize = new Size(2048, 2048),
            }, lease.Content, ct);
            image.Mutate(x => x.AutoOrient());
            return (LithophaneImage.CreateMap(image, s, ct), (double)image.Width / image.Height);
        }
        catch (Exception ex) when (ex is UnknownImageFormatException or InvalidImageContentException)
        {
            throw new LithophaneException("invalid_image");
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new LithophaneException("source_unavailable", 404);
        }
        finally { gate.Semaphore.Release(); }
    }

    // Strips are only the checkpoints of assembly. Once the STL is committed
    // they would double the project's storage, so their ownership is released
    // and their bytes removed unless shared content still owns them. A failed
    // physical delete is left to ordinary storage reconciliation.
    private async Task ReleaseStripsAsync(Guid projectId, CancellationToken ct)
    {
        var keys = await db.LithophaneStrips.Where(x => x.ProjectId == projectId).Select(x => x.StorageKey).ToListAsync(ct);
        if (keys.Count == 0) return;
        await db.LithophaneStrips.Where(x => x.ProjectId == projectId).ExecuteDeleteAsync(ct);
        foreach (var key in keys.Distinct())
        {
            try { await LithophaneArtifacts.DeleteUnownedAsync(db, artifacts, key, ct); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning("Lithophane strip cleanup deferred ({ExceptionType}).", ex.GetType().Name);
            }
        }
    }

    // Records a strip only onto the map it was drawn from, for an unfinished
    // project of the strip's engine; 0 when a reset or publication came first.
    internal static Task<int> InsertStripAsync(AppDbContext db, LithophaneStrip strip, string mapKey, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO lithophane_strips ("ProjectId", "FirstRow", "EndRow", "StorageKey", "EngineVersion")
            SELECT {strip.ProjectId}, {strip.FirstRow}, {strip.EndRow}, {strip.StorageKey}, {strip.EngineVersion}
            WHERE EXISTS (SELECT 1 FROM lithophane_projects
                WHERE "Id" = {strip.ProjectId} AND "PixelMapStorageKey" = {mapKey}
                  AND "EngineVersion" = {strip.EngineVersion} AND "ArtifactStorageKey" IS NULL)
            ON CONFLICT ("ProjectId", "FirstRow") DO NOTHING
            """, ct);

    // True when every durable checkpoint of the project belongs to this engine.
    private async Task<bool> CheckpointsCurrentAsync(Guid projectId, CancellationToken ct)
    {
        var p = await db.LithophaneProjects.AsNoTracking().Where(x => x.Id == projectId)
            .Select(x => new { x.EngineVersion, x.PixelMapStorageKey, x.PixelMapEngineVersion }).SingleAsync(ct);
        if (p.EngineVersion != LithophaneEngine.Current) return false;
        if (p.PixelMapStorageKey is not null && !LithophaneEngine.MapReusable(p.PixelMapEngineVersion)) return false;
        return !await db.LithophaneStrips.AnyAsync(x => x.ProjectId == projectId
            && x.EngineVersion != LithophaneEngine.Current, ct);
    }

    // Moves an unfinished project to this engine in one transaction, under the
    // same row lock delete uses: every strip goes (strips of two engines are
    // never joined), the pixel map goes only if this engine would draw it
    // differently. A published STL is never touched. Bytes no longer owned are
    // removed after the commit, or left to storage reconciliation.
    internal async Task ResetCheckpointsAsync(Guid projectId, CancellationToken ct)
    {
        var keys = new List<string>();
        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            keys.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            if (db.Database.IsNpgsql())
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    SELECT 1 FROM lithophane_projects WHERE "Id" = {projectId} FOR UPDATE
                    """, ct);
            var p = await db.LithophaneProjects.AsNoTracking().SingleOrDefaultAsync(x => x.Id == projectId, ct);
            if (p is null || p.ArtifactStorageKey is not null) { await tx.CommitAsync(ct); return; }
            keys.AddRange(await db.LithophaneStrips.Where(x => x.ProjectId == projectId).Select(x => x.StorageKey).ToListAsync(ct));
            await db.LithophaneStrips.Where(x => x.ProjectId == projectId).ExecuteDeleteAsync(ct);
            var keepMap = p.PixelMapStorageKey is not null && LithophaneEngine.MapReusable(p.PixelMapEngineVersion);
            if (p.PixelMapStorageKey is { } map && !keepMap) keys.Add(map);
            var unfinished = db.LithophaneProjects.Where(x => x.Id == projectId && x.ArtifactStorageKey == null);
            if (keepMap)
                await unfinished.ExecuteUpdateAsync(x => x.SetProperty(v => v.EngineVersion, LithophaneEngine.Current), ct);
            else
                await unfinished.ExecuteUpdateAsync(x => x.SetProperty(v => v.EngineVersion, LithophaneEngine.Current)
                    .SetProperty(v => v.PixelMapStorageKey, (string?)null), ct);
            await tx.CommitAsync(ct);
        });
        foreach (var key in keys.Distinct())
        {
            try { await LithophaneArtifacts.DeleteUnownedAsync(db, artifacts, key, ct); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning("Lithophane checkpoint cleanup deferred ({ExceptionType}).", ex.GetType().Name);
            }
        }
    }

    public async Task RunSliceAsync(Guid projectId, JobContext context, CancellationToken ct)
    {
        var p = await db.LithophaneProjects.SingleOrDefaultAsync(x => x.Id == projectId, ct);
        if (p is null) return;
        // A project of a newer engine than this binary (a rollback) is never
        // drawn with older code.
        if (p.EngineVersion > LithophaneEngine.Current) throw new LithophaneException("unsupported_version");
        var effective = await permissions.GetCurrentAsync(p.OwnerUserId, ct);
        if (!effective.Has(Permissions.LaboratoryAccess) || !effective.Has(Permissions.LaboratoryLithophanes))
        {
            await CancelWorkAsync(); return;
        }
        if (p.ArtifactStorageKey is not null)
        {
            // Retry after publication, before the job's success commit or the
            // strip release finished: only the release can still be pending.
            await ReleaseStripsAsync(p.Id, ct);
            return;
        }
        var s = Settings(p); Validate(s);
        var grid = new LithophaneGrid(s);
        var units = 0;
        // Checkpoints drawn by another engine (an upgrade mid-job, or a strip
        // an older worker wrote during the upgrade) are discarded before any
        // new one is drawn; a still valid map is kept.
        if (!await CheckpointsCurrentAsync(p.Id, ct))
        {
            await ResetCheckpointsAsync(p.Id, ct);
            await db.Entry(p).ReloadAsync(ct);
            if (p.ArtifactStorageKey is not null) return;
            units++;
        }
        if (p.PixelMapStorageKey is null)
        {
            Image<La16> map;
            try
            {
                map = p.SourceFileItemId == TextOnlySource
                    ? LithophaneImage.CreateMap(null, s, ct)
                    : (await ReadMapAsync(p.OwnerUserId, p.FileItemId ?? Guid.Empty, s, ct)).Map;
            }
            catch (LithophaneException ex) when (ex.Code == "source_unavailable") { await CancelWorkAsync(); return; }
            using (map)
            {
                await using var encoded = new MemoryStream();
                await map.SaveAsPngAsync(encoded, ct); encoded.Position = 0;
                await using var staged = await artifacts.StageAsync(encoded, ct);
                await StoragePublish.PublishOwnedAsync(db, artifacts, staged, async (stored, token) =>
                {
                    // A reclaimed lease can overlap a slow old worker. The
                    // first committed map wins; all strips must use that map,
                    // including when the source FileItem changed meanwhile.
                    await db.LithophaneProjects.Where(x => x.Id == p.Id && x.PixelMapStorageKey == null
                            && x.EngineVersion == LithophaneEngine.Current)
                        .ExecuteUpdateAsync(x => x.SetProperty(v => v.PixelMapStorageKey, stored.StorageKey)
                            .SetProperty(v => v.PixelMapEngineVersion, LithophaneEngine.Current), token);
                }, ct);
                await db.Entry(p).ReloadAsync(ct);
                if (p.PixelMapStorageKey is null) throw new LithophaneException("source_unavailable", 404);
            }
            units++;
        }

        var mapKey = p.PixelMapStorageKey!;
        var strips = await db.LithophaneStrips.AsNoTracking().Where(x => x.ProjectId == p.Id)
            .OrderBy(x => x.FirstRow).ToListAsync(ct);
        var next = 0;
        foreach (var strip in strips)
        {
            if (strip.FirstRow != next || strip.EngineVersion != LithophaneEngine.Current)
                throw new LithophaneException("invalid_checkpoint");
            next = strip.EndRow;
        }
        if (context.ShouldYield(units)) { Yield(next); return; }

        await using (var stream = await artifacts.OpenReadAsync(mapKey, ct))
        using (var map = await Image.LoadAsync<La16>(stream, ct))
        {
            while (next < grid.Rows)
            {
                ct.ThrowIfCancellationRequested();
                if (await CancellationRequestedAsync(context.JobId, ct)) throw new OperationCanceledException(ct);
                if (context.ShouldYield(units)) { Yield(next); return; }
                var end = Math.Min(grid.Rows, next + StripRows);
                await using var records = new MemoryStream();
                LithophaneMesh.WriteStrip(records, s, map, next, end, ct); records.Position = 0;
                await using var staged = await artifacts.StageAsync(records, ct);
                var strip = new LithophaneStrip
                {
                    ProjectId = p.Id, FirstRow = next, EndRow = end, EngineVersion = LithophaneEngine.Current,
                };
                var reset = false;
                await StoragePublish.PublishOwnedAsync(db, artifacts, staged, async (stored, token) =>
                {
                    strip.StorageKey = stored.StorageKey;
                    // Lease recovery can briefly overlap the previous worker.
                    // Both calculate identical immutable bytes; only one row
                    // may own a given strip, with no failed INSERT transaction.
                    // Only onto the map this strip was drawn from, of this
                    // engine: a reset in between makes the insert a no-op.
                    var inserted = await InsertStripAsync(db, strip, mapKey, token);
                    if (inserted > 0) return;
                    if (await db.LithophaneStrips.AsNoTracking().AnyAsync(x =>
                            x.ProjectId == strip.ProjectId && x.FirstRow == strip.FirstRow
                            && x.EndRow == strip.EndRow && x.StorageKey == strip.StorageKey
                            && x.EngineVersion == strip.EngineVersion, token)) return;
                    if (!await db.LithophaneProjects.AsNoTracking().AnyAsync(x => x.Id == strip.ProjectId
                            && x.PixelMapStorageKey == mapKey && x.EngineVersion == LithophaneEngine.Current
                            && x.ArtifactStorageKey == null, token))
                    {
                        reset = true; return;
                    }
                    throw new LithophaneException("invalid_checkpoint");
                }, ct);
                if (reset)
                {
                    // The checkpoints were reset under this worker: start again
                    // from what is durable in the next slice.
                    context.RequestContinuation(JobYieldReasons.SliceBudget,
                        JsonSerializer.Serialize(new { Version = 1, NextRow = 0 }));
                    return;
                }
                strips.Add(strip); next = end; units++;
                await context.ReportProgressAsync(next, grid.Rows, "geometry", ct);
            }
        }
        if (context.ShouldYield(units)) { Yield(next); return; }

        // A bounded, retryable assembly stage: at most ~100 MB streamed through
        // a 64 KB buffer. Its mutable temporary file is never a checkpoint.
        var temp = Path.Combine(Path.GetTempPath(), $"nubarca-lithophane-{Guid.NewGuid():N}");
        await using var assembled = new FileStream(temp, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None,
            65536, FileOptions.DeleteOnClose | FileOptions.Asynchronous | FileOptions.SequentialScan);
        LithophaneMesh.WriteHeader(assembled, grid);
        foreach (var strip in strips)
        {
            ct.ThrowIfCancellationRequested();
            await using var part = await artifacts.OpenReadAsync(strip.StorageKey, ct);
            await part.CopyToAsync(assembled, 65536, ct);
        }
        if (assembled.Length != grid.StlBytes) throw new LithophaneException("invalid_artifact");
        assembled.Position = 0;
        await using var finalStage = await artifacts.StageAsync(assembled, ct);
        if (await CancellationRequestedAsync(context.JobId, ct)) throw new OperationCanceledException(ct);
        var published = false;
        await StoragePublish.PublishOwnedAsync(db, artifacts, finalStage, async (stored, token) =>
        {
            // Published only if every strip it joined is still this engine's
            // and the map they were drawn from: never strips of two engines.
            var keys = strips.Select(x => x.StorageKey).ToList();
            var current = await db.LithophaneStrips.AsNoTracking().Where(x => x.ProjectId == p.Id).ToListAsync(token);
            if (current.Count != strips.Count
                || current.Any(x => x.EngineVersion != LithophaneEngine.Current || !keys.Contains(x.StorageKey)))
                return;
            published = await db.LithophaneProjects.Where(x => x.Id == p.Id && x.ArtifactStorageKey == null
                    && x.PixelMapStorageKey == mapKey && x.EngineVersion == LithophaneEngine.Current)
                .ExecuteUpdateAsync(x => x.SetProperty(v => v.ArtifactStorageKey, stored.StorageKey)
                    .SetProperty(v => v.ArtifactSizeBytes, grid.StlBytes)
                    .SetProperty(v => v.ArtifactTriangleCount, grid.TriangleCount), token) > 0;
        }, ct);
        if (!published)
        {
            await db.Entry(p).ReloadAsync(ct);
            if (p.ArtifactStorageKey is null)
            {
                context.RequestContinuation(JobYieldReasons.SliceBudget,
                    JsonSerializer.Serialize(new { Version = 1, NextRow = 0 }));
                return;
            }
        }
        await ReleaseStripsAsync(p.Id, ct);

        void Yield(int row)
        {
            if (context.IsCancellationRequested) throw new OperationCanceledException(ct);
            context.RequestContinuation(
                context.HigherPriorityWaiting ? JobYieldReasons.HigherPriority : JobYieldReasons.SliceBudget,
                JsonSerializer.Serialize(new { Version = 1, NextRow = row }));
        }
        async Task CancelWorkAsync()
        {
            await jobs.RequestCancellationAsync(context.JobId, ct);
            context.MarkCancellationRequested();
            throw new OperationCanceledException(ct);
        }
    }
}
