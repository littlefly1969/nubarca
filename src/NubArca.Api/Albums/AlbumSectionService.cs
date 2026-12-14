using Microsoft.EntityFrameworkCore;
using NubArca.Api.Albums.Sharing;
using NubArca.Api.Data;
using NubArca.Api.Domain;

namespace NubArca.Api.Albums;

public sealed record AlbumSectionDto(Guid Id, string Name, bool IsSystem, int ItemCount);

// What the album page needs to draw its subalbum row: every subalbum with its
// count, how many photographs are in none, and whether the caller may curate.
public sealed record AlbumSectionListDto(
    Guid AlbumId,
    IReadOnlyList<AlbumSectionDto> Sections,
    int UnsectionedCount,
    bool CanEdit);

public sealed record CreateAlbumSectionRequest(string? Name);
public sealed record RenameAlbumSectionRequest(string? Name);

// Move photographs of the album into a subalbum, or out of every subalbum
// when SectionId is null.
public sealed record AssignAlbumSectionRequest(Guid? SectionId, IReadOnlyList<Guid>? FileItemIds);
public sealed record AssignAlbumSectionResult(int Requested, int Moved);

public enum AlbumSectionOutcome
{
    Ok,
    NotFound,
    Forbidden,
    Invalid,
    DuplicateName,
    TooMany,
    // The product's own subalbum is filled by the product, never by a move.
    SystemSection,
}

public sealed record AlbumSectionResult<T>(AlbumSectionOutcome Outcome, T? Value = default, string? Error = null);

/// <summary>
/// Subalbums of one album (<see cref="AlbumSection"/>). Read by anybody who may
/// see the album; written by its owner and its Editors — the album's own rule,
/// asked of the album's own access resolver, so a subalbum never acquires a
/// permission of its own.
/// </summary>
public interface IAlbumSectionService
{
    Task<AlbumSectionResult<AlbumSectionListDto>> ListAsync(
        Guid albumId, Guid actorUserId, CancellationToken cancellationToken = default);

    Task<AlbumSectionResult<AlbumSectionDto>> CreateAsync(
        Guid albumId, Guid actorUserId, string? name, CancellationToken cancellationToken = default);

    Task<AlbumSectionResult<AlbumSectionDto>> RenameAsync(
        Guid albumId, Guid sectionId, Guid actorUserId, string? name, CancellationToken cancellationToken = default);

    Task<AlbumSectionResult<bool>> DeleteAsync(
        Guid albumId, Guid sectionId, Guid actorUserId, CancellationToken cancellationToken = default);

    Task<AlbumSectionResult<AssignAlbumSectionResult>> AssignAsync(
        Guid albumId, Guid actorUserId, Guid? sectionId, IReadOnlyList<Guid> fileItemIds,
        CancellationToken cancellationToken = default);
}

public sealed class AlbumSectionService : IAlbumSectionService
{
    public const int MaxAssignItems = 3000;

    private readonly AppDbContext _db;
    private readonly IAlbumAccessResolver _access;
    private readonly TimeProvider _clock;

    public AlbumSectionService(AppDbContext db, IAlbumAccessResolver access, TimeProvider clock)
    {
        _db = db;
        _access = access;
        _clock = clock;
    }

    public async Task<AlbumSectionResult<AlbumSectionListDto>> ListAsync(
        Guid albumId, Guid actorUserId, CancellationToken cancellationToken = default)
    {
        var grant = await _access.ResolveAsync(albumId, actorUserId, cancellationToken);
        if (grant is null) return new(AlbumSectionOutcome.NotFound);

        var sections = await _db.AlbumSections.AsNoTracking()
            .Where(s => s.AlbumId == albumId)
            .OrderBy(s => s.SortOrder).ThenBy(s => s.Name)
            .Select(s => new { s.Id, s.Name, s.SystemKey })
            .ToListAsync(cancellationToken);

        // Counted over the photographs the caller can actually be shown.
        var servable = _access.ServableMediaIds(grant);
        var counts = await _db.AlbumItems.AsNoTracking()
            .Where(ai => ai.AlbumId == albumId && servable.Contains(ai.FileItemId))
            .GroupBy(ai => ai.SectionId)
            .Select(g => new { SectionId = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);
        var bySection = counts.Where(c => c.SectionId != null)
            .ToDictionary(c => c.SectionId!.Value, c => c.Count);

        return new(AlbumSectionOutcome.Ok, new AlbumSectionListDto(
            albumId,
            sections.Select(s => new AlbumSectionDto(
                s.Id, s.Name, s.SystemKey != null, bySection.GetValueOrDefault(s.Id))).ToList(),
            counts.Where(c => c.SectionId == null).Sum(c => c.Count),
            CanCurate(grant)));
    }

    // EVERY WRITE to an album's subalbums runs in one transaction that first
    // takes the album's row lock (LockAlbumAsync). Writers of one album are
    // therefore serialized — the name check, the count limit, a move and a
    // delete each see a settled list — while other albums are untouched. The
    // database backs the two rules that matter most on its own as well: the
    // case-folded unique name and the composite key that keeps a membership
    // inside its album.

    public async Task<AlbumSectionResult<AlbumSectionDto>> CreateAsync(
        Guid albumId, Guid actorUserId, string? name, CancellationToken cancellationToken = default)
    {
        var denied = await AuthorizeWriteAsync(albumId, actorUserId, cancellationToken);
        if (denied is not null) return new(denied.Value);
        if (Normalize(name) is not string normalized) return new(AlbumSectionOutcome.Invalid, Error: "invalid_name");

        return await LockedAsync(_db, albumId, async () =>
        {
            var existing = await _db.AlbumSections.AsNoTracking().Where(s => s.AlbumId == albumId)
                .Select(s => new { s.NameKey, s.SortOrder, s.SystemKey }).ToListAsync(cancellationToken);
            // The limit is the host's own subalbums; the product's do not use it up.
            if (existing.Count(s => s.SystemKey == null) >= AlbumSectionLimits.MaxSectionsPerAlbum)
                return new AlbumSectionResult<AlbumSectionDto>(AlbumSectionOutcome.TooMany);
            var key = NameKeyOf(normalized);
            if (existing.Any(s => s.NameKey == key))
                return new AlbumSectionResult<AlbumSectionDto>(AlbumSectionOutcome.DuplicateName);

            var now = _clock.GetUtcNow().UtcDateTime;
            var section = new AlbumSection
            {
                Id = Guid.NewGuid(),
                AlbumId = albumId,
                Name = normalized,
                NameKey = key,
                SortOrder = existing.Count == 0 ? 1 : existing.Max(s => s.SortOrder) + 1,
                CreatedAt = now,
                UpdatedAt = now,
            };
            _db.AlbumSections.Add(section);
            await _db.SaveChangesAsync(cancellationToken);
            return new AlbumSectionResult<AlbumSectionDto>(
                AlbumSectionOutcome.Ok, new AlbumSectionDto(section.Id, section.Name, false, 0));
        }, cancellationToken) ?? new(AlbumSectionOutcome.NotFound);
    }

    public async Task<AlbumSectionResult<AlbumSectionDto>> RenameAsync(
        Guid albumId, Guid sectionId, Guid actorUserId, string? name, CancellationToken cancellationToken = default)
    {
        var denied = await AuthorizeWriteAsync(albumId, actorUserId, cancellationToken);
        if (denied is not null) return new(denied.Value);
        if (Normalize(name) is not string normalized) return new(AlbumSectionOutcome.Invalid, Error: "invalid_name");

        return await LockedAsync(_db, albumId, async () =>
        {
            var section = await _db.AlbumSections
                .FirstOrDefaultAsync(s => s.Id == sectionId && s.AlbumId == albumId, cancellationToken);
            if (section is null) return new AlbumSectionResult<AlbumSectionDto>(AlbumSectionOutcome.NotFound);

            var key = NameKeyOf(normalized);
            if (await _db.AlbumSections.AnyAsync(
                    s => s.AlbumId == albumId && s.Id != sectionId && s.NameKey == key, cancellationToken))
                return new AlbumSectionResult<AlbumSectionDto>(AlbumSectionOutcome.DuplicateName);

            section.Name = normalized;
            section.NameKey = key;
            section.UpdatedAt = _clock.GetUtcNow().UtcDateTime;
            await _db.SaveChangesAsync(cancellationToken);

            var count = await _db.AlbumItems.AsNoTracking()
                .CountAsync(ai => ai.AlbumId == albumId && ai.SectionId == sectionId, cancellationToken);
            return new AlbumSectionResult<AlbumSectionDto>(AlbumSectionOutcome.Ok,
                new AlbumSectionDto(section.Id, section.Name, section.SystemKey != null, count));
        }, cancellationToken) ?? new(AlbumSectionOutcome.NotFound);
    }

    public async Task<AlbumSectionResult<bool>> DeleteAsync(
        Guid albumId, Guid sectionId, Guid actorUserId, CancellationToken cancellationToken = default)
    {
        var denied = await AuthorizeWriteAsync(albumId, actorUserId, cancellationToken);
        if (denied is not null) return new(denied.Value);

        // The photographs stay in the album, with no subalbum. Deleting the
        // product's own subalbum is allowed too: what the party sent before is
        // recorded on its moderation rows, not here, and the next one sent (or
        // re-approved) makes the subalbum again.
        return await LockedAsync(_db, albumId, async () =>
        {
            if (!await _db.AlbumSections.AnyAsync(s => s.Id == sectionId && s.AlbumId == albumId, cancellationToken))
                return new AlbumSectionResult<bool>(AlbumSectionOutcome.NotFound);
            await _db.AlbumItems
                .Where(ai => ai.AlbumId == albumId && ai.SectionId == sectionId)
                .ExecuteUpdateAsync(u => u.SetProperty(ai => ai.SectionId, (Guid?)null), cancellationToken);
            await _db.AlbumSections
                .Where(s => s.Id == sectionId && s.AlbumId == albumId)
                .ExecuteDeleteAsync(cancellationToken);
            return new AlbumSectionResult<bool>(AlbumSectionOutcome.Ok, true);
        }, cancellationToken) ?? new(AlbumSectionOutcome.NotFound);
    }

    public async Task<AlbumSectionResult<AssignAlbumSectionResult>> AssignAsync(
        Guid albumId, Guid actorUserId, Guid? sectionId, IReadOnlyList<Guid> fileItemIds,
        CancellationToken cancellationToken = default)
    {
        var denied = await AuthorizeWriteAsync(albumId, actorUserId, cancellationToken);
        if (denied is not null) return new(denied.Value);
        if (fileItemIds.Count == 0 || fileItemIds.Count > MaxAssignItems)
        {
            return new(AlbumSectionOutcome.Invalid, Error: "invalid_items");
        }
        var ids = fileItemIds.Distinct().ToList();

        // Under the album's lock a concurrent delete cannot remove the target
        // between this check and the move.
        return await LockedAsync(_db, albumId, async () =>
        {
            if (sectionId is Guid target)
            {
                var systemKey = await _db.AlbumSections.AsNoTracking()
                    .Where(s => s.Id == target && s.AlbumId == albumId)
                    .Select(s => new { s.SystemKey })
                    .FirstOrDefaultAsync(cancellationToken);
                if (systemKey is null)
                    return new AlbumSectionResult<AssignAlbumSectionResult>(AlbumSectionOutcome.NotFound);
                // "Sent before the party" says where a photograph CAME FROM;
                // moving an ordinary one in would make the subalbum say
                // something untrue. Moving out of it is filing, and allowed.
                if (systemKey.SystemKey is not null)
                    return new AlbumSectionResult<AssignAlbumSectionResult>(AlbumSectionOutcome.SystemSection);
            }

            // Only memberships of THIS album move; an id that is not one is
            // skipped without saying so, like every other bulk album write.
            var moved = await _db.AlbumItems
                .Where(ai => ai.AlbumId == albumId && ids.Contains(ai.FileItemId))
                .ExecuteUpdateAsync(u => u.SetProperty(ai => ai.SectionId, sectionId), cancellationToken);
            return new AlbumSectionResult<AssignAlbumSectionResult>(
                AlbumSectionOutcome.Ok, new AssignAlbumSectionResult(ids.Count, moved));
        }, cancellationToken) ?? new(AlbumSectionOutcome.NotFound);
    }

    /// <summary>
    /// The product's own subalbum of <paramref name="albumId"/> for
    /// <paramref name="systemKey"/>, created with <paramref name="defaultName"/>
    /// the first time it is needed; null when the album no longer exists. No
    /// authorization: the caller is the product. Serialized with every other
    /// subalbum write of the album, so it needs no race recovery, and it does
    /// not count against the host's limit of subalbums.
    /// </summary>
    public static Task<Guid?> EnsureSystemSectionAsync(
        AppDbContext db, Guid albumId, string systemKey, string defaultName, DateTime now,
        CancellationToken cancellationToken) =>
        LockedAsync<Guid?>(db, albumId, async () =>
        {
            var existing = await db.AlbumSections.AsNoTracking()
                .Where(s => s.AlbumId == albumId && s.SystemKey == systemKey)
                .Select(s => (Guid?)s.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (existing is Guid id) return id;

            var names = await db.AlbumSections.AsNoTracking()
                .Where(s => s.AlbumId == albumId)
                .Select(s => new { s.NameKey, s.SortOrder })
                .ToListAsync(cancellationToken);
            // The host may already have a subalbum of that name; the product's
            // own takes a numbered one rather than adopting the host's.
            var name = defaultName;
            for (var n = 2; names.Any(s => s.NameKey == NameKeyOf(name)); n++) name = $"{defaultName} ({n})";

            var section = new AlbumSection
            {
                Id = Guid.NewGuid(),
                AlbumId = albumId,
                Name = name,
                NameKey = NameKeyOf(name),
                SystemKey = systemKey,
                SortOrder = names.Count == 0 ? 1 : names.Max(s => s.SortOrder) + 1,
                CreatedAt = now,
                UpdatedAt = now,
            };
            db.AlbumSections.Add(section);
            await db.SaveChangesAsync(cancellationToken);
            return section.Id;
        }, cancellationToken);

    // Runs `work` in a transaction holding the album's row lock (joining the
    // caller's transaction when there is one). Null when the album is gone.
    private static async Task<T?> LockedAsync<T>(
        AppDbContext db, Guid albumId, Func<Task<T>> work, CancellationToken cancellationToken)
    {
        await using var transaction = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;
        var locked = await db.Database.ExecuteSqlRawAsync(
            "UPDATE albums SET \"UpdatedAt\" = \"UpdatedAt\" WHERE \"Id\" = {0}",
            [albumId], cancellationToken);
        if (locked != 1) return default;
        try
        {
            var result = await work();
            if (transaction is not null) await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            db.ChangeTracker.Clear();
            throw;
        }
    }

    private async Task<AlbumSectionOutcome?> AuthorizeWriteAsync(
        Guid albumId, Guid actorUserId, CancellationToken cancellationToken)
    {
        var grant = await _access.ResolveAsync(albumId, actorUserId, cancellationToken);
        if (grant is null) return AlbumSectionOutcome.NotFound;
        return CanCurate(grant) ? null : AlbumSectionOutcome.Forbidden;
    }

    private static bool CanCurate(AlbumAccessGrant grant) =>
        grant.IsOwner || AlbumRoles.CanEdit(grant.Role);

    /// <summary>The uniqueness key of a subalbum name: case folded, culture-free.</summary>
    public static string NameKeyOf(string name) => name.ToUpperInvariant();

    public static string? Normalize(string? name)
    {
        var trimmed = name?.Trim();
        if (string.IsNullOrEmpty(trimmed)) return null;
        if (trimmed.Length > AlbumSectionLimits.MaxNameLength) return null;
        return trimmed.Any(char.IsControl) ? null : trimmed;
    }
}
