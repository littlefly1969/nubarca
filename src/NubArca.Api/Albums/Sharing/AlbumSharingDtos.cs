namespace NubArca.Api.Albums.Sharing;

// SHARE-ALBUM-01 wire contracts.
//
// PRIVACY RULES ENCODED IN THESE SHAPES — none of them is incidental:
//
//  * No EMAIL ADDRESS of another user is ever serialised. NubArca has no public
//    handle: `User.Email` is the only unique human-typeable identifier and
//    `User.DisplayName` is the only field already shown as an identity. So an
//    invitation is addressed BY exact email (which the inviter already knows,
//    because they typed it) and every listing renders only a display name.
//  * No user id of another user is ever serialised. An owner addresses a member
//    row by its MembershipId, which is scoped to this album and useless
//    elsewhere.
//  * No `PersonId`, person name, face assignment, suggested group, AI caption or
//    owner-private annotation appears in any shape here. The recipient receives
//    media access, not the owner's semantic layer.
//  * No file NAME appears in the shared item shape. A filename is owner-authored
//    free text that can carry a person's name ("compleanno di Marco.jpg"); the
//    public Party surface already omits it for the same reason and the viewer
//    does not need it.
//  * No StorageKey, BlobId, SHA-256, physical path, thumbnail key or HLS
//    derivative id appears anywhere. Every media URL is album-scoped and is
//    re-authorized on use; a URL is a route, not a capability.

// ── Owner-facing: managing who this album is shared with ────────────────────

// One row of the owner's member list. `DisplayName` is the member's
// User.DisplayName — never their email, never their user id. `MembershipId`
// addresses this row for update/revoke.
//
// `MaskedEmail` ("m•••i@nubarca.local") exists because DisplayName is NOT
// unique: without it an owner with two members called "Mario Rossi" cannot tell
// which one to revoke. It is served ONLY here, only to the album owner, and only
// ever masked — see RecipientEmailMask for why that is the right amount.
public sealed record AlbumMemberDto(
    Guid MembershipId,
    string DisplayName,
    string MaskedEmail,
    string Role,
    string State,
    bool AllowOriginalDownload,
    DateTime InvitedAt,
    DateTime? AcceptedAt,
    DateTime? DeclinedAt,
    DateTime? RevokedAt,
    // PARTY-GUEST-MESSAGES-01. A narrow delegation, NOT a role: this member may
    // moderate the album's party messages and gains no other Party or album
    // authority. Rendered as a checkbox beside the role, never as a fourth role.
    bool CanManagePartyMessages = false);

// Step 1 of inviting: the owner types an exact email and gets back the display
// name to confirm they have the right person. Deliberately NOT a prefix or
// substring search — a prefix search over a unique account identifier is a
// directory-enumeration primitive, and the contract asks for the complete
// directory not to be exposed.
public sealed record ResolveAlbumRecipientRequest(string? Email);

// The confirmation shown before sending. Carries only the display name: the
// owner already holds the email (they typed it), so echoing it back adds
// nothing, and not returning it keeps emails out of every response body.
public sealed record ResolveAlbumRecipientResponse(string DisplayName);

// Step 2: send the invitation. `Role` defaults to viewer and, in
// SHARE-ALBUM-01, viewer is the only assignable value.
public sealed record InviteAlbumMemberRequest(
    string? Email,
    string? Role = null,
    bool AllowOriginalDownload = false);

// Owner changes a member's per-member permissions. Both fields are per-member
// grants that the ROLE does not carry, which is why they travel together on one
// route. `CanManagePartyMessages` is optional so an older client that only knows
// about downloads cannot clear a delegation it never sent.
public sealed record UpdateAlbumMemberRequest(
    bool AllowOriginalDownload,
    bool? CanManagePartyMessages = null);

// SHARE-ALBUM-02: owner promotes Viewer → Contributor or demotes Contributor →
// Viewer. Owner-only and audited. Editor is refused here exactly as it is on
// invite: it is in the catalog for SHARE-ALBUM-03, and nothing implements the
// permissions it would imply.
//
// A separate request/route from UpdateAlbumMemberRequest on purpose — changing
// what somebody may DO is a different decision from changing whether they may
// download, and conflating them would make one audit event ambiguous.
public sealed record ChangeAlbumMemberRoleRequest(string? Role);

// One item of an album as the OWNER sees it for moderation: their own media and
// every linked contribution, with provenance. Additive — contributions
// deliberately do NOT flow into the owner's gallery, library or album
// workspace, so nothing already there changes shape.
//
// `ContributorDisplayName` / `ContributorMaskedEmail` are null for the owner's
// own items. When present they use the SAME privacy-safe disambiguation as the
// member list (see RecipientEmailMask): display names are not unique, and the
// owner must be able to tell two contributors apart before removing one's item.
public sealed record AlbumContentItem(
    // SHARE-ALBUM-03: the membership row's stable id. This is what a reorder
    // names — not the file — so the contract stays unambiguous.
    Guid AlbumItemId,
    Guid FileItemId,
    string Kind,
    string ThumbnailUrl,
    // "owner" when the album owner added their own media, "contribution" when a
    // collaborator linked media they own.
    string Origin,
    string? ContributorDisplayName,
    string? ContributorMaskedEmail,
    // The current state of the SOURCE file, so the owner can tell "this
    // collaborator withdrew it" from "the source is temporarily unavailable".
    // One of AlbumContentSourceStates.
    string SourceState,
    DateTime AddedAt,
    // True when this item is the album's CHOSEN cover. False for every item
    // when the album falls back to a derived cover.
    bool IsCover);

// The owner/editor moderation view, wrapped so the album's concurrency token
// travels with the items a caller is about to reorder or remove from.
//
// One PAGE of the album in its curated order. `TotalCount` is the whole album,
// so a row can say "37 of 520" while the rest is unread. `NextCursor` is the
// AlbumItemId of the last row returned, or null when the album ends here — see
// AlbumContentQuery for how a continuation is bound to `Version`.
public sealed record AlbumContentResponse(
    int Version,
    Guid? CoverFileItemId,
    bool CanEdit,
    IReadOnlyList<AlbumContentItem> Items,
    int TotalCount,
    string? NextCursor);

// One request for a page of the curation view.
//
// The cursor is deliberately NOT opaque: it is the AlbumItemId of the last row
// the caller holds, and the page continues after that row's position. That is
// what lets a curator keep scrolling after their OWN edit without re-reading
// what they already have — a server-confirmed mutation took the album from
// exactly the version they hold to the next one, so they apply it locally and
// continue after whichever row is now last.
//
// `ExpectedVersion` is what makes that safe, and a continuation must carry it.
// A page is served only while the album is still at that version; if anybody
// else changed it the answer is a conflict and the client starts again from
// the top — never a page of one version appended to rows of another.
public sealed record AlbumContentQuery(int Limit, Guid? After, int? ExpectedVersion)
{
    public const int DefaultLimit = 40;
    public const int MaxLimit = 100;
}

public enum AlbumContentReadOutcome
{
    Ok,
    // No album, or a caller who may not curate it. One value for both: a
    // non-curator must not learn the album exists.
    NotFound,
    // The album is no longer at the version the continuation was read at.
    VersionConflict,
    // The cursor names no row of this album — at a matching version that can
    // only be a foreign or invented id.
    InvalidCursor,
}

public sealed record AlbumContentReadResult(
    AlbumContentReadOutcome Outcome,
    AlbumContentResponse? Content = null,
    // Populated on VersionConflict, so the client learns what it missed.
    int? CurrentVersion = null);

public static class AlbumContentOrigins
{
    // The album owner's own media, added by them.
    public const string Owner = "owner";

    // A collaborator's media, linked by that collaborator. Still owned by them,
    // still in their library, withdrawable by them at any time.
    public const string Contribution = "contribution";
}

public static class AlbumContentSourceStates
{
    // Present and servable right now.
    public const string Available = "available";

    // The row is still here, but the source cannot currently be served: the
    // file was soft-deleted, moved out of the media library, moved into the
    // owner's Private Vault, or its contributor's membership ended. The owner
    // sees it so they can clean up; nobody can open it.
    public const string Unavailable = "unavailable";
}

public enum AlbumContributionResult
{
    Ok,
    // Album missing, or the actor holds no active accepted membership on it.
    // One value for both: a non-member must not learn the album exists.
    AlbumNotAccessible,
    // The actor's membership does not permit contributing (Viewer).
    RoleNotPermitted,
    // The file is missing, not the actor's, soft-deleted, out of the media
    // library, vaulted, or not displayable media. One value, no existence leak.
    FileNotContributable,
    // The item is already in this album.
    AlreadyPresent,
}

// The outcome of a BULK contribution. Deliberately narrower than
// AlbumContributionResult: per-file outcomes are counts, not values, because
// naming which ids were skipped would leak whether they exist. Only the two
// whole-request refusals survive as distinct results.
public enum AlbumBulkContributionResult
{
    Ok,
    // Album missing, or the actor holds no active accepted membership on it.
    AlbumNotAccessible,
    // The actor's membership does not permit contributing (Viewer).
    RoleNotPermitted,
}

public enum AlbumItemRemovalResult
{
    Ok,
    // No such item in an album the actor can act on — or the actor is not
    // entitled to remove this particular item.
    NotFound,
}

// ── Recipient-facing: albums shared with me ─────────────────────────────────

// One tile of a shared album's cover mosaic. The URL is album-scoped: it only
// resolves while the caller still holds a grant on THIS album.
public sealed record SharedAlbumCoverItem(
    Guid FileItemId,
    string Kind,
    string ThumbnailUrl);

// A live album another user has shared with the caller. `OwnerDisplayName` makes
// the "owned by somebody else" state visible; `Role` and `AllowOriginalDownload`
// let the client hide controls it must not offer (the server enforces them
// regardless).
public sealed record SharedAlbumSummary(
    Guid AlbumId,
    string Name,
    string? Description,
    string OwnerDisplayName,
    string Role,
    bool AllowOriginalDownload,
    int ItemCount,
    DateTime SharedAt,
    IReadOnlyList<SharedAlbumCoverItem> CoverItems);

public sealed record SharedAlbumDetail(
    Guid AlbumId,
    string Name,
    string? Description,
    string OwnerDisplayName,
    string Role,
    bool AllowOriginalDownload,
    int ItemCount,
    // SHARE-ALBUM-03: the optimistic-concurrency token the caller must echo on
    // any editorial mutation, and `canEdit` so a client knows whether to render
    // the controls at all. The server enforces both regardless.
    int Version,
    bool CanEdit,
    // The chosen cover while this member is shown it (else null: the album
    // derives one), and the album's date order — "desc" newest first or "asc".
    Guid? CoverFileItemId,
    string SortDirection);

// One media item of a shared album. `Kind` is "image" | "video".
// `DownloadUrl` is null unless the membership permits originals — and the
// endpoint re-checks the same permission, so hiding it is a UI courtesy, not the
// control. `Width`/`Height` are DISPLAY dimensions (EXIF quarter-turns already
// applied) so the media wall can reserve a correctly-shaped tile.
public sealed record SharedAlbumItem(
    Guid FileItemId,
    string Kind,
    string ThumbnailUrl,
    string PreviewUrl,
    string? PosterUrl,
    string? VideoUrl,
    string? DownloadUrl,
    // SHARE-ALBUM-03: the membership row's stable id, so a client holding this
    // list can express a reorder without conflating files and memberships.
    Guid AlbumItemId,
    int? Width,
    int? Height,
    DateTime AddedAt,
    // SHARE-ALBUM-02: may THIS caller withdraw this item? True only for their
    // own contribution (they own the file and they added it), so the client can
    // offer "Withdraw contribution" on exactly the items the server would
    // accept it for. Deliberately a capability, not an identity: the shared
    // viewer never learns WHO contributed the other items — that provenance
    // belongs to the album owner's moderation surface alone.
    bool CanWithdraw);

// The media kinds a recipient may slice a shared album by.
//
// This is the ONLY dimension a shared album can be filtered on, and it is safe
// precisely because it is nothing new: `Kind` is already on every
// SharedAlbumItem, derived from the server-detected MediaCategory. Filename
// search, People, capture date, GPS, favourites, ratings, library folders and
// every other owner-library filter are deliberately absent — a filter that
// needed owner-private metadata to answer would be that metadata, leaked one
// question at a time.
public static class SharedAlbumItemKinds
{
    public const string All = "all";
    public const string Image = "image";
    public const string Video = "video";

    public static bool IsKnown(string? value) =>
        value is All or Image or Video;

    // Absent/empty means "all", which is what a client that has never heard of
    // the parameter sends. Anything else unknown is a refusal, not a default:
    // silently widening a misspelled filter would show media the caller did not
    // ask for.
    public static bool TryNormalize(string? value, out string kind)
    {
        kind = string.IsNullOrWhiteSpace(value) ? All : value.Trim().ToLowerInvariant();
        return IsKnown(kind);
    }
}

// One request for a page of a shared album's items. `Limit` is already clamped
// by the endpoint — the service does not re-interpret it.
// `Section` narrows to one subalbum, or to the photographs in none.
public sealed record SharedAlbumItemQuery(string Kind, string? Cursor, int Limit, NubArca.Api.Media.AlbumSectionSelector? Section = null)
{
    public const int DefaultLimit = 120;
    public const int MaxLimit = 500;

    public static SharedAlbumItemQuery All() => new(SharedAlbumItemKinds.All, null, DefaultLimit);
}

// One page of a shared album, in its curated order.
//
// The three counts describe the WHOLE album regardless of the active kind, so
// the recipient's tabs can be labelled without a second request and without
// each tab meaning a different total. They count exactly what
// ListSharedItemsAsync would serve — a member's own unavailable media, a
// withdrawn contribution and a vaulted original are outside all three.
public sealed record SharedAlbumItemsPage(
    IReadOnlyList<SharedAlbumItem> Items,
    // Null means "this was the last page", never "ask again".
    string? NextCursor,
    int Total,
    int PhotoCount,
    int VideoCount);

// An invitation the caller has been sent and has not answered. Shows enough to
// decide (who, what album, how many items, what it permits) and nothing more —
// no media URLs, because a pending invitation grants no access to the content.
public sealed record AlbumInvitationDto(
    Guid MembershipId,
    Guid AlbumId,
    string AlbumName,
    string? AlbumDescription,
    string OwnerDisplayName,
    string Role,
    bool AllowOriginalDownload,
    int ItemCount,
    DateTime InvitedAt);

// ── Service outcomes ────────────────────────────────────────────────────────

// Expected, guardable outcomes of an invite. The endpoint maps these to status
// codes; the service never throws for any of them.
public enum InviteAlbumMemberResult
{
    Ok,
    // The album is missing or not the caller's. Same value for both: the caller
    // must not learn that somebody else's album exists.
    AlbumNotFound,
    // No active user holds that exact email — OR the address belongs to a
    // disabled account. One value for both, so a disabled account cannot be
    // distinguished from a nonexistent one.
    RecipientUnavailable,
    // The owner tried to invite themselves.
    RecipientIsOwner,
    // A pending or accepted membership already exists for this recipient.
    AlreadyInvited,
    // The requested role is not assignable in this slice.
    RoleNotAssignable,
    InvalidEmail,
}

public enum AlbumInvitationResponseResult
{
    Ok,
    // No pending invitation with that id is addressed to the caller.
    NotFound,
}

public enum AlbumMemberMutationResult
{
    Ok,
    // The album is missing/foreign, or no such membership belongs to it.
    NotFound,
}
