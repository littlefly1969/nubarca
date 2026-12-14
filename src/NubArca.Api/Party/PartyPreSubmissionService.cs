using Microsoft.EntityFrameworkCore;
using NubArca.Api.Albums;
using NubArca.Api.Data;
using NubArca.Api.Domain;

namespace NubArca.Api.Party;

// --- DTOs -------------------------------------------------------------------

// What the guest's invitation shows about sending media before the party.
// `Open` false hides the whole affordance; counts never identify anybody.
public sealed record PartyPreSubmissionStatusDto(bool Open, int Max, int Used, int Remaining);

public sealed record PartyPreSubmissionResultDto(
    int Accepted,
    int Rejected,
    int QuotaRejected,
    int Remaining);

// The host's side: the per-guest budget, what the slideshow plays, and how
// much is in the "sent before" subalbum (approved and still to approve).
public sealed record PartyPreSubmissionSettingsDto(
    int MaxPerGuest,
    string SlideshowSource,
    Guid? SectionId,
    int ApprovedCount,
    int PendingCount);

public sealed record PartyPreSubmissionSettingsRequest(int? MaxPerGuest, string? SlideshowSource);

/// <summary>
/// Who is sending, and into what: one resolved pre-party upload target. A
/// personal invitation carries its group; the party's own link carries the
/// browser's participant (which may not exist yet on a read).
/// </summary>
public sealed record PartyPreSubmissionTarget(
    Guid PartyId,
    Guid OwnerUserId,
    Guid AlbumId,
    Guid LinkId,
    int Max,
    Guid? ParticipantId,
    Guid? InvitationGroupId);

public interface IPartyPreSubmissionService
{
    /// <summary>The party's own link (the QR's view token), before the party.</summary>
    Task<PartyPreSubmissionTarget?> ResolveForLinkAsync(
        PartyAccess access, Guid? participantId, CancellationToken cancellationToken = default);

    /// <summary>A personal invitation, before the party.</summary>
    Task<PartyPreSubmissionTarget?> ResolveForInvitationAsync(
        PartyInvitationAccess access, CancellationToken cancellationToken = default);

    Task<PartyPreSubmissionStatusDto> StatusAsync(
        PartyPreSubmissionTarget target, CancellationToken cancellationToken = default);

    /// <summary>
    /// Stores what the guest sent. <paramref name="current"/> resolves the
    /// target again from the guest's token, as it stands NOW: it is asked
    /// before each file and once more at each file's point of acceptance, so a
    /// batch that outlives a revoked link, a lowered budget or the party
    /// starting stops taking files at that moment.
    /// </summary>
    Task<PartyPreSubmissionResultDto> SubmitAsync(
        PartyPreSubmissionTarget target, IReadOnlyList<IFormFile> files,
        Func<CancellationToken, Task<PartyPreSubmissionTarget?>> current,
        CancellationToken cancellationToken = default);

    Task<PartyPreSubmissionSettingsDto?> GetSettingsAsync(
        Guid ownerUserId, Guid albumId, CancellationToken cancellationToken = default);

    Task<PartyPreSubmissionSettingsDto?> UpdateSettingsAsync(
        Guid ownerUserId, Guid albumId, int? maxPerGuest, string? slideshowSource,
        CancellationToken cancellationToken = default);
}

public static class PartyPreSubmissionLimits
{
    public const int MaxPerGuest = 50;

    // ABUSE GUARD for the party as a whole. The party's own link limits a
    // BROWSER, not a person: anybody holding the QR can clear their cookies and
    // get a fresh budget. Whatever that costs is bounded here: once this many
    // sent-before media wait for the host, the door takes nothing more until
    // the host has gone through them. Personal invitations count too.
    public const int MaxPendingPerParty = 500;

    // What the product calls the subalbum it makes. The host may rename it:
    // the party finds it by its system key, never by this name.
    public const string DefaultSectionName = "Inviate prima della festa";

    public static bool IsValidMax(int value) => value is >= 0 and <= MaxPerGuest;
}

/// <summary>
/// MEDIA SENT FROM THE INVITATION, BEFORE THE PARTY.
///
/// <para>Every guest — the holder of a personal invitation and anybody who has
/// the party's own link — may send up to the host's number of photos and
/// videos while the party is announced and not yet happening. They land in
/// the party album's "sent before" subalbum, always waiting for the host, and
/// nothing about them is public until the host approves them.</para>
///
/// <para>The budget is claimed inside the upload's own transaction, against
/// the budget as it stands at that moment (see <c>AdmitAsync</c>), so the
/// count only ever moves together with a stored upload. A host who declines a
/// photograph is judging the photograph, not refunding the guest.</para>
/// </summary>
public sealed class PartyPreSubmissionService : IPartyPreSubmissionService
{
    private readonly AppDbContext _db;
    private readonly IPartyUploadService _uploads;
    private readonly IPartyCapabilityPolicy _capabilities;
    private readonly TimeProvider _clock;

    public PartyPreSubmissionService(
        AppDbContext db, IPartyUploadService uploads, IPartyCapabilityPolicy capabilities, TimeProvider clock)
    {
        _db = db;
        _uploads = uploads;
        _capabilities = capabilities;
        _clock = clock;
    }

    public async Task<PartyPreSubmissionTarget?> ResolveForLinkAsync(
        PartyAccess access, Guid? participantId, CancellationToken cancellationToken = default)
    {
        if (!IsBefore(access.Experience)) return null;
        var max = await _db.PartyAlbumLinks.AsNoTracking()
            .Where(l => l.Id == access.PartyAlbumLinkId)
            .Select(l => l.MaxPreSubmissionsPerGuest)
            .FirstOrDefaultAsync(cancellationToken);
        if (max <= 0 || !await ContributionsAllowedAsync(access.OwnerUserId, cancellationToken)) return null;
        return new PartyPreSubmissionTarget(
            access.PartyId, access.OwnerUserId, access.MainAlbumId, access.PartyAlbumLinkId,
            max, participantId, null);
    }

    public async Task<PartyPreSubmissionTarget?> ResolveForInvitationAsync(
        PartyInvitationAccess access, CancellationToken cancellationToken = default)
    {
        if (!IsBefore(access.Experience)) return null;

        // The party's CURRENT link carries the host's budget, as it carries
        // every other per-guest quota. A party whose link is off takes nothing.
        var link = await ActiveLinkQuery(access.PartyId)
            .Select(l => new { l.Id, l.AlbumId, l.MaxPreSubmissionsPerGuest })
            .FirstOrDefaultAsync(cancellationToken);
        if (link is null || link.MaxPreSubmissionsPerGuest <= 0) return null;

        var albumId = await MainAlbumAsync(access.PartyId, access.OwnerUserId, cancellationToken);
        if (albumId is not Guid album) return null;
        if (!await ContributionsAllowedAsync(access.OwnerUserId, cancellationToken)) return null;

        return new PartyPreSubmissionTarget(
            access.PartyId, access.OwnerUserId, album, link.Id,
            link.MaxPreSubmissionsPerGuest, null, access.GroupId);
    }

    public async Task<PartyPreSubmissionStatusDto> StatusAsync(
        PartyPreSubmissionTarget target, CancellationToken cancellationToken = default)
    {
        var used = await UsedAsync(target, cancellationToken);
        return new PartyPreSubmissionStatusDto(true, target.Max, used, Math.Max(0, target.Max - used));
    }

    public async Task<PartyPreSubmissionResultDto> SubmitAsync(
        PartyPreSubmissionTarget target, IReadOnlyList<IFormFile> files,
        Func<CancellationToken, Task<PartyPreSubmissionTarget?>> current,
        CancellationToken cancellationToken = default)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        var section = await AlbumSectionService.EnsureSystemSectionAsync(
            _db, target.AlbumId, AlbumSectionSystemKeys.PartyPreSubmissions,
            PartyPreSubmissionLimits.DefaultSectionName, now, cancellationToken);
        if (section is not Guid sectionId)
        {
            // The album went away under the door.
            return new PartyPreSubmissionResultDto(0, files.Count, 0, 0);
        }
        var pre = new PartyPreSubmission(
            sectionId, target.ParticipantId, target.InvitationGroupId,
            ct => AdmitAsync(target, current, ct));

        int accepted = 0, rejected = 0, quotaRejected = 0;
        for (var i = 0; i < files.Count; i++)
        {
            // Cheap early answer: a door that has closed since the last file
            // stores no more bytes. The binding decision is still AdmitAsync.
            var still = await current(cancellationToken);
            if (still is null || !SameDoor(target, still))
            {
                quotaRejected += files.Count - i;
                break;
            }

            var file = files[i];
            PartyUploadOutcome outcome;
            try
            {
                await using var stream = file.OpenReadStream();
                outcome = await _uploads.UploadAsync(
                    target.OwnerUserId, target.AlbumId,
                    file.FileName, file.ContentType, file.Length, stream,
                    target.LinkId, requireApproval: true,
                    cancellationToken: cancellationToken, preSubmission: pre);
            }
            catch (OperationCanceledException)
            {
                // The upload's transaction rolled back with the claim in it.
                throw;
            }
            catch
            {
                outcome = PartyUploadOutcome.Failed;
            }

            if (outcome.IsAccepted()) accepted++;
            else if (outcome is PartyUploadOutcome.QuotaPhotoExhausted or PartyUploadOutcome.QuotaVideoExhausted) quotaRejected++;
            else rejected++;
        }

        var used = await UsedAsync(target, cancellationToken);
        var max = (await current(cancellationToken))?.Max ?? target.Max;
        return new PartyPreSubmissionResultDto(accepted, rejected, quotaRejected, Math.Max(0, max - used));
    }

    public async Task<PartyPreSubmissionSettingsDto?> GetSettingsAsync(
        Guid ownerUserId, Guid albumId, CancellationToken cancellationToken = default)
    {
        var link = await OwnerActiveLinkQuery(ownerUserId, albumId)
            .Select(l => new { l.MaxPreSubmissionsPerGuest, l.SlideshowSource })
            .FirstOrDefaultAsync(cancellationToken);
        if (link is null) return null;

        var sectionId = await _db.AlbumSections.AsNoTracking()
            .Where(s => s.AlbumId == albumId && s.SystemKey == AlbumSectionSystemKeys.PartyPreSubmissions)
            .Select(s => (Guid?)s.Id)
            .FirstOrDefaultAsync(cancellationToken);
        var statuses = await _db.PartyUploadItems.AsNoTracking()
            .Where(u => u.OwnerUserId == ownerUserId && u.AlbumId == albumId && u.IsPreSubmission
                && (u.Status == PartyUploadStatuses.Approved || u.Status == PartyUploadStatuses.Pending))
            .Where(u => _db.FileItems.Any(f => f.Id == u.FileItemId && f.DeletedAt == null))
            .GroupBy(u => u.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        return new PartyPreSubmissionSettingsDto(
            link.MaxPreSubmissionsPerGuest,
            PartySlideshowSources.IsKnown(link.SlideshowSource) ? link.SlideshowSource : PartySlideshowSources.Mixed,
            sectionId,
            statuses.Where(s => s.Status == PartyUploadStatuses.Approved).Sum(s => s.Count),
            statuses.Where(s => s.Status == PartyUploadStatuses.Pending).Sum(s => s.Count));
    }

    public async Task<PartyPreSubmissionSettingsDto?> UpdateSettingsAsync(
        Guid ownerUserId, Guid albumId, int? maxPerGuest, string? slideshowSource,
        CancellationToken cancellationToken = default)
    {
        var link = await OwnerActiveLinkQuery(ownerUserId, albumId)
            .AsTracking()
            .FirstOrDefaultAsync(cancellationToken);
        if (link is null) return null;

        if (maxPerGuest is int max) link.MaxPreSubmissionsPerGuest = max;
        if (slideshowSource is not null) link.SlideshowSource = slideshowSource;
        link.UpdatedAt = _clock.GetUtcNow().UtcDateTime;
        await _db.SaveChangesAsync(cancellationToken);
        return await GetSettingsAsync(ownerUserId, albumId, cancellationToken);
    }

    // --- internals --------------------------------------------------------

    // Before the party, with the guest experience fully open.
    private static bool IsBefore(PartyGuestExperience experience) =>
        experience.Phase == PartyGuestPhase.Before && experience.Access == PartyGuestAccessMode.Full;

    // The host's ROLE must permit guest contributions at all. Asked of the
    // policy directly: the resolved grant folds the phase in, and before the
    // party every live capability reads false by design.
    private async Task<bool> ContributionsAllowedAsync(Guid ownerUserId, CancellationToken cancellationToken) =>
        (await _capabilities.ForOwnerAsync(ownerUserId, cancellationToken)).Contributions;

    private IQueryable<PartyAlbumLink> ActiveLinkQuery(Guid partyId)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        return _db.PartyAlbumLinks.AsNoTracking()
            .Where(l => l.PartyId == partyId && l.Enabled && l.RevokedAt == null
                && (l.ExpiresAt == null || l.ExpiresAt > now))
            .OrderByDescending(l => l.CreatedAt);
    }

    private IQueryable<PartyAlbumLink> OwnerActiveLinkQuery(Guid ownerUserId, Guid albumId)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        return _db.PartyAlbumLinks.AsNoTracking()
            .Where(l => l.AlbumId == albumId && l.OwnerUserId == ownerUserId && l.Enabled && l.RevokedAt == null
                && (l.ExpiresAt == null || l.ExpiresAt > now))
            .OrderByDescending(l => l.CreatedAt);
    }

    private async Task<Guid?> MainAlbumAsync(Guid partyId, Guid ownerUserId, CancellationToken cancellationToken)
    {
        var albumId = await _db.PartyMediaSources.AsNoTracking()
            .Where(s => s.PartyId == partyId && s.Role == PartyMediaSourceRoles.Main)
            .OrderBy(s => s.SortOrder).ThenBy(s => s.AlbumId)
            .Select(s => (Guid?)s.AlbumId)
            .FirstOrDefaultAsync(cancellationToken);
        if (albumId is not Guid id) return null;
        var owned = await _db.Albums.AsNoTracking()
            .AnyAsync(a => a.Id == id && a.OwnerUserId == ownerUserId, cancellationToken);
        return owned ? id : null;
    }

    private async Task<int> UsedAsync(PartyPreSubmissionTarget target, CancellationToken cancellationToken)
    {
        if (target.InvitationGroupId is Guid group)
        {
            return await _db.PartyInvitationGroups.AsNoTracking()
                .Where(g => g.Id == group).Select(g => g.PreSubmissionCount)
                .FirstOrDefaultAsync(cancellationToken);
        }
        if (target.ParticipantId is Guid participant)
        {
            return await _db.PartyParticipants.AsNoTracking()
                .Where(p => p.Id == participant).Select(p => p.PreSubmissionCount)
                .FirstOrDefaultAsync(cancellationToken);
        }
        return 0;
    }

    // THE POINT OF ACCEPTANCE, inside the upload's transaction.
    //
    //  1. Lock the party link's row. Every guest of the party — link or
    //     invitation — and the host's settings change take this same row, so
    //     the budget read below cannot change before the commit.
    //  2. Resolve the guest's door again from its token: revoked link or
    //     invitation, the party having started, the role losing contributions,
    //     a budget of 0 — all read now, not when the batch began.
    //  3. The party-wide guard, then ONE statement that claims the guest's
    //     slot against the CURRENT budget. It commits with the upload or rolls
    //     back with it; there is nothing to refund.
    private async Task<bool> AdmitAsync(
        PartyPreSubmissionTarget target,
        Func<CancellationToken, Task<PartyPreSubmissionTarget?>> current,
        CancellationToken cancellationToken)
    {
        var (table, id) = Counter(target);
        if (id is not Guid key) return false;

        await _db.Database.ExecuteSqlRawAsync(
            "UPDATE party_album_links SET \"UpdatedAt\" = \"UpdatedAt\" WHERE \"Id\" = {0}",
            [target.LinkId], cancellationToken);

        var now = await current(cancellationToken);
        if (now is null || !SameDoor(target, now) || now.Max <= 0) return false;

        var pending = await _db.PartyUploadItems.AsNoTracking()
            .Where(u => u.AlbumId == target.AlbumId && u.IsPreSubmission && u.Status == PartyUploadStatuses.Pending)
            .Where(u => _db.PartyAlbumLinks.Any(l => l.Id == u.PartyAlbumLinkId && l.PartyId == target.PartyId))
            .CountAsync(cancellationToken);
        if (pending >= PartyPreSubmissionLimits.MaxPendingPerParty) return false;

        // Table and column names are constants.
        var affected = await _db.Database.ExecuteSqlRawAsync(
            $"UPDATE {table} SET \"PreSubmissionCount\" = \"PreSubmissionCount\" + 1 "
            + "WHERE \"Id\" = {0} AND \"PreSubmissionCount\" < {1}",
            [key, now.Max],
            cancellationToken);
        return affected == 1;
    }

    // The same guest, through the same door, into the same album.
    private static bool SameDoor(PartyPreSubmissionTarget a, PartyPreSubmissionTarget b) =>
        a.PartyId == b.PartyId && a.AlbumId == b.AlbumId && a.LinkId == b.LinkId
        && a.ParticipantId == b.ParticipantId && a.InvitationGroupId == b.InvitationGroupId;

    private static (string Table, Guid? Id) Counter(PartyPreSubmissionTarget target) =>
        target.InvitationGroupId is Guid group
            ? ("party_invitation_groups", group)
            : ("party_participants", target.ParticipantId);
}
