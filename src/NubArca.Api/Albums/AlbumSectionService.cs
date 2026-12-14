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

    public async Task<AlbumSectionResult<AlbumSectionDto>> CreateAsync(
        Guid albumId, Guid actorUserId, string? name, CancellationToken cancellationToken = default)
    {
        var denied = await AuthorizeWriteAsync(albumId, actorUserId, cancellationToken);
        if (denied is not null) return new(denied.Value);
        if (Normalize(name) is not string normalized) return new(AlbumSectionOutcome.Invalid, Error: "invalid_name");

        var existing = await _db.AlbumSections.Where(s => s.AlbumId == albumId)
            .Select(s => new { s.Name, s.SortOrder }).ToListAsync(cancellationToken);
        if (existing.Count >= AlbumSectionLimits.MaxSectionsPerAlbum) return new(AlbumSectionOutcome.TooMany);
        if (existing.Any(s => SameName(s.Name, normalized))) return new(AlbumSectionOutcome.DuplicateName);

        var now = _clock.GetUtcNow().UtcDateTime;
        var section = new AlbumSection
        {
            Id = Guid.NewGuid(),
            AlbumId = albumId,
            Name = normalized,
            SortOrder = existing.Count == 0 ? 1 : existing.Max(s => s.SortOrder) + 1,
            CreatedAt = now,
            UpdatedAt = now,
        };
        _db.AlbumSections.Add(section);
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // A concurrent create of the same name lost the unique index race.
            _db.Entry(section).State = EntityState.Detached;
            return new(AlbumSectionOutcome.DuplicateName);
        }
        return new(AlbumSectionOutcome.Ok, new AlbumSectionDto(section.Id, section.Name, false, 0));
    }

    public async Task<AlbumSectionResult<AlbumSectionDto>> RenameAsync(
        Guid albumId, Guid sectionId, Guid actorUserId, string? name, CancellationToken cancellationToken = default)
    {
        var denied = await AuthorizeWriteAsync(albumId, actorUserId, cancellationToken);
        if (denied is not null) return new(denied.Value);
        if (Normalize(name) is not string normalized) return new(AlbumSectionOutcome.Invalid, Error: "invalid_name");

        var section = await _db.AlbumSections
            .FirstOrDefaultAsync(s => s.Id == sectionId && s.AlbumId == albumId, cancellationToken);
        if (section is null) return new(AlbumSectionOutcome.NotFound);

        var clash = await _db.AlbumSections.AsNoTracking()
            .Where(s => s.AlbumId == albumId && s.Id != sectionId)
            .Select(s => s.Name).ToListAsync(cancellationToken);
        if (clash.Any(n => SameName(n, normalized))) return new(AlbumSectionOutcome.DuplicateName);

        section.Name = normalized;
        section.UpdatedAt = _clock.GetUtcNow().UtcDateTime;
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return new(AlbumSectionOutcome.DuplicateName);
        }

        var count = await _db.AlbumItems.AsNoTracking()
            .CountAsync(ai => ai.AlbumId == albumId && ai.SectionId == sectionId, cancellationToken);
        return new(AlbumSectionOutcome.Ok,
            new AlbumSectionDto(section.Id, section.Name, section.SystemKey != null, count));
    }

    public async Task<AlbumSectionResult<bool>> DeleteAsync(
        Guid albumId, Guid sectionId, Guid actorUserId, CancellationToken cancellationToken = default)
    {
        var denied = await AuthorizeWriteAsync(albumId, actorUserId, cancellationToken);
        if (denied is not null) return new(denied.Value);

        var exists = await _db.AlbumSections
            .AnyAsync(s => s.Id == sectionId && s.AlbumId == albumId, cancellationToken);
        if (!exists) return new(AlbumSectionOutcome.NotFound);

        // The photographs stay in the album, with no subalbum. Done explicitly
        // (and not only by the SetNull key) so the provider never decides it.
        await using var transaction = _db.Database.CurrentTransaction is null
            ? await _db.Database.BeginTransactionAsync(cancellationToken)
            : null;
        await _db.AlbumItems
            .Where(ai => ai.AlbumId == albumId && ai.SectionId == sectionId)
            .ExecuteUpdateAsync(u => u.SetProperty(ai => ai.SectionId, (Guid?)null), cancellationToken);
        await _db.AlbumSections
            .Where(s => s.Id == sectionId && s.AlbumId == albumId)
            .ExecuteDeleteAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return new(AlbumSectionOutcome.Ok, true);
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

        if (sectionId is Guid target
            && !await _db.AlbumSections.AnyAsync(s => s.Id == target && s.AlbumId == albumId, cancellationToken))
        {
            return new(AlbumSectionOutcome.NotFound);
        }

        var ids = fileItemIds.Distinct().ToList();
        // Only memberships of THIS album move; an id that is not one is skipped
        // without saying so, like every other bulk album write.
        var moved = await _db.AlbumItems
            .Where(ai => ai.AlbumId == albumId && ids.Contains(ai.FileItemId))
            .ExecuteUpdateAsync(u => u.SetProperty(ai => ai.SectionId, sectionId), cancellationToken);
        return new(AlbumSectionOutcome.Ok, new AssignAlbumSectionResult(ids.Count, moved));
    }

    /// <summary>
    /// The product's own subalbum of <paramref name="albumId"/> for
    /// <paramref name="systemKey"/>, created with <paramref name="defaultName"/>
    /// the first time it is needed. No authorization: the caller is the product.
    /// </summary>
    public static async Task<Guid> EnsureSystemSectionAsync(
        AppDbContext db, Guid albumId, string systemKey, string defaultName, DateTime now,
        CancellationToken cancellationToken)
    {
        var existing = await db.AlbumSections.AsNoTracking()
            .Where(s => s.AlbumId == albumId && s.SystemKey == systemKey)
            .Select(s => (Guid?)s.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (existing is Guid id) return id;

        var names = await db.AlbumSections.AsNoTracking()
            .Where(s => s.AlbumId == albumId)
            .Select(s => new { s.Name, s.SortOrder })
            .ToListAsync(cancellationToken);
        // The host may already have a subalbum of that name; the product's own
        // takes a numbered one rather than adopting the host's.
        var name = defaultName;
        for (var n = 2; names.Any(s => SameName(s.Name, name)); n++) name = $"{defaultName} ({n})";

        var section = new AlbumSection
        {
            Id = Guid.NewGuid(),
            AlbumId = albumId,
            Name = name,
            SystemKey = systemKey,
            SortOrder = names.Count == 0 ? 1 : names.Max(s => s.SortOrder) + 1,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.AlbumSections.Add(section);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return section.Id;
        }
        catch (DbUpdateException)
        {
            // Two first uploads raced; the other one made it.
            db.Entry(section).State = EntityState.Detached;
            return await db.AlbumSections.AsNoTracking()
                .Where(s => s.AlbumId == albumId && s.SystemKey == systemKey)
                .Select(s => s.Id)
                .FirstAsync(cancellationToken);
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

    private static bool SameName(string a, string b) =>
        string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    public static string? Normalize(string? name)
    {
        var trimmed = name?.Trim();
        if (string.IsNullOrEmpty(trimmed)) return null;
        if (trimmed.Length > AlbumSectionLimits.MaxNameLength) return null;
        return trimmed.Any(char.IsControl) ? null : trimmed;
    }
}
