namespace NubArca.Api.Domain;

// A PUBLIC capability OF A PARTY. When Enabled (and not revoked/expired) an
// unauthenticated visitor holding the link's token may view party-safe DERIVED
// media (metadata-stripped thumbnails/previews) of the party's main album —
// never originals, never metadata, never owner/AI/face internals.
//
// The name is historical: this row was the closest thing the product had to a
// party before Party existed. It is deliberately NOT replaced by a "V2" table —
// the token system, its three purpose-bound derivations and every service built
// on it are correct, so the party became its ROOT (PartyId) instead, and
// OwnerUserId/AlbumId stayed as a projection of the party and its main source.
//
// SECURITY: only the token HASH is stored (TokenHash). The raw token is NEVER
// persisted. The raw token is a deterministic, high-entropy value derived on
// demand via HMAC-SHA256(serverSecret, Id) so an owner-authorized surface (the
// owner settings API and the owner's own paired TV) can re-render the QR
// without the server ever holding the raw secret at rest. Re-enabling party
// mode creates a NEW row (new Id → new token) so a previously-shared QR/link
// stops working (see PartyLinkService.EnableAsync).
public class PartyAlbumLink
{
    public Guid Id { get; set; }

    /// <summary>
    /// The party this capability belongs to — the AUTHORITATIVE identity of
    /// what a token unlocks.
    ///
    /// <para>A link is one QR for one party, and a party outlives its links: it
    /// may be revoked and re-minted many times for the same event. That is why
    /// this is a foreign key to <see cref="Party"/> rather than the party being
    /// inferred from the pair below.</para>
    /// </summary>
    public Guid PartyId { get; set; }

    /// <summary>
    /// COMPATIBILITY PROJECTION of the party's owner. Authoritative data lives
    /// on <see cref="Party.OwnerUserId"/>; this column is kept because every
    /// owner-scoped Party query in the system already filters on it, and
    /// rewriting them all to join the party would be churn without a behaviour
    /// change. It is written from the party and never diverges from it.
    /// </summary>
    public Guid OwnerUserId { get; set; }

    /// <summary>
    /// COMPATIBILITY PROJECTION of the party's <c>main</c> media source.
    /// Authoritative data lives in <see cref="PartyMediaSource"/>; the public
    /// resolver reads the party's main source and every downstream service
    /// keeps working on an album id, exactly as before. Written whenever the
    /// main source is established and never diverges from it.
    /// </summary>
    public Guid AlbumId { get; set; }

    // SHA-256 hex of the derived public VIEW/download token. Raw token never stored.
    public string TokenHash { get; set; } = string.Empty;

    // SHA-256 hex of the derived public UPLOAD token — a SEPARATE token from the
    // view token so upload can be controlled/revoked independently. Nullable so
    // the additive migration needs no backfill; new links always set it. Raw
    // token never stored.
    public string? UploadTokenHash { get; set; }

    // SHA-256 hex of the derived public PRINT token — a THIRD token for the same
    // link, purpose-bound to physical printing. Separate from the view token by
    // design: reading an album and putting paper through a printer are different
    // powers, and the view token must never acquire the second. Nullable so the
    // additive migration needs no backfill; set when print is first configured.
    // Raw token never stored.
    public string? PrintTokenHash { get; set; }

    // The party-mode on/off state for this link (the master switch). A disabled
    // or revoked link is rejected on every public request (live revocation).
    public bool Enabled { get; set; }

    // Sub-switch: whether anonymous UPLOAD is currently accepted for this link.
    // Only meaningful while Enabled; disabling the party master kills upload too.
    public bool UploadEnabled { get; set; }

    // When true, new anonymous uploads land as PENDING (PartyUploadItem) and are
    // NOT visible on the public party page / TV until the owner approves them.
    // Default false: uploads stay immediately visible, matching the low-friction
    // party behavior. Never rotates the view/upload tokens when toggled.
    public bool RequireUploadApproval { get; set; }

    // When true, a new guest MESSAGE lands as pending and is not projected to
    // the TV until a manager approves it. Deliberately independent of
    // RequireUploadApproval: a host may well want every photo through instantly
    // and every written greeting read first, or the reverse. Changing it
    // governs NEW submissions only — turning approval off does not publish the
    // backlog somebody already declined to approve.
    public bool RequireMessageApproval { get; set; }

    /// <summary>
    /// Whether this party takes MESSAGES FOR THE SLIDESHOW at all.
    ///
    /// <para>The third of three independent contributions, beside
    /// <see cref="UploadEnabled"/> (photographs) and
    /// <see cref="GuestbookEnabled"/> (the book). A host may run a shared album
    /// with nothing written on the television, or a guest book with no
    /// television at all, and none of those three answers the other two.</para>
    ///
    /// <para><b>True by default, which is what every party written before this
    /// column meant.</b> Switching it off is not a deletion: existing greetings
    /// stay in the database and stay administrable, they simply stop being
    /// eligible for any projection, and the guest surface stops offering the
    /// composer at all rather than showing a disabled one. Switching it back on
    /// returns them to whatever their moderation state already said.</para>
    /// </summary>
    public bool SlideshowMessagesEnabled { get; set; } = true;

    /// <summary>
    /// Whether this party keeps a GUEST BOOK.
    ///
    /// <para>Off by default, including for every party that existed before the
    /// column: a book is a thing a host decides to keep, and materialising one
    /// for parties nobody asked would fill the guest surface with an empty
    /// keepsake.</para>
    ///
    /// <para>Switching it off hides the surface and refuses new dedications; it
    /// deletes nothing. Entries wait, in the state they were in, for the host to
    /// change their mind.</para>
    /// </summary>
    public bool GuestbookEnabled { get; set; }

    /// <summary>
    /// When true, a new DEDICATION lands as pending and is not shown in the
    /// public book until a manager approves it.
    ///
    /// <para>The same decision the host already makes about photographs and
    /// about greetings, made separately for the same reason those two are
    /// separate: a host may want the wall curated and the book open, or the
    /// reverse. Changing it governs NEW submissions only.</para>
    /// </summary>
    public bool RequireGuestbookApproval { get; set; }

    // --- The guest book, LIVE ---
    //
    // Two decisions the regia makes during the evening, separate from each
    // other and from whether the book takes memories at all (GuestbookEnabled):
    // letting the room READ the whole book on their phones, and putting the
    // book on the party's television. Neither implies the other, and neither
    // changes what a guest may write.

    /// <summary>
    /// Whether, while the party is LIVE, guests are offered "Guarda il
    /// Guestbook" and read the whole book. Off by default.
    ///
    /// <para>Off, a guest still writes memories and still reads THEIR OWN; the
    /// rest of the book waits for the regia. It governs the LIVE phase only:
    /// after the party the book reads exactly as it always has, and nothing a
    /// guest may WRITE depends on it.</para>
    /// </summary>
    public bool GuestbookViewingEnabled { get; set; }

    /// <summary>
    /// Whether the regia has put the guest book on the party's television.
    /// RUNTIME state: off by default, never copied by a duplicate, cleared when
    /// the party leaves LIVE.
    ///
    /// <para>It is a REQUEST, not the screen. What a television shows is
    /// decided by <c>TvPartyPresentations.Decide</c>, where the game always
    /// wins and an empty book yields to the slideshow; this flag is one input.
    /// The commands that set it and the game commands that take the screen
    /// serialise on this row, so the two are never both granted.</para>
    /// </summary>
    public bool GuestbookTvActive { get; set; }

    /// <summary>
    /// The concurrency token of the guest book's live controls: every command
    /// quotes it and spends one — the discipline the game's own session version
    /// follows. Starts at 0.
    /// </summary>
    public int GuestbookControlVersion { get; set; }

    // --- Slideshow timing (owner-configurable, TV-facing) ---
    // How long a PHOTO holds the party slideshow, in seconds. The TV reads these
    // through its album-items context; changing either takes effect on the TV's
    // next poll WITHOUT rotating a token or restarting the slideshow.
    public int PhotoSlideSeconds { get; set; } = PartySlideshowDefaults.PhotoSeconds;

    // The MOST a single video may monopolise the party slideshow, in seconds.
    // This bounds the SLIDESHOW, never the file: the stored video is untouched
    // and plays in full anywhere else. A video shorter than the cap advances on
    // its natural end.
    public int MaxVideoSlideSeconds { get; set; } = PartySlideshowDefaults.MaxVideoSeconds;

    // --- Per-participant upload quotas ---
    // Maximum media of each kind ONE participant may contribute through this
    // link. 0 means unlimited, which is the default and the historical
    // behaviour. Photo and video quotas are independent: exhausting one never
    // blocks the other. Lowering a quota below what a participant has already
    // used deletes nothing — it simply leaves them no remaining slots.
    public int MaxPhotoUploadsPerParticipant { get; set; }
    public int MaxVideoUploadsPerParticipant { get; set; }

    /// <summary>
    /// Greetings ONE guest may submit through this link. 0 is unlimited, which
    /// is the default and what every party before this column meant.
    ///
    /// A submitted greeting spends a slot whether it lands visible or pending,
    /// and moderation never gives one back: hiding or rejecting a message is a
    /// judgement about the message, not a refund. Otherwise a host who declines
    /// something would be handing the guest another go at sending it.
    /// </summary>
    public int MaxMessagesPerParticipant { get; set; }

    /// <summary>
    /// Dedications ONE guest may write in the book through this link. 0 is
    /// unlimited, which is the default and what every party before this column
    /// meant.
    ///
    /// Its own budget, not a share of the greetings': a message is read out
    /// once during the evening and a dedication is kept for ever, so a host who
    /// wants many of one and few of the other is asking for two numbers. The
    /// spending rule is the greetings' rule — a dedication spends a slot
    /// whether it lands visible or pending, and hiding or rejecting one never
    /// gives it back.
    /// </summary>
    public int MaxGuestbookEntriesPerParticipant { get; set; }

    /// <summary>
    /// Media ONE guest may send from the invitation BEFORE the party — photos
    /// and videos counted together. 0, the default and what every party before
    /// this column meant, means the invitation offers no upload at all. Counted
    /// per personal invitation, and per browser on the party's own link.
    /// </summary>
    public int MaxPreSubmissionsPerGuest { get; set; }

    /// <summary>
    /// What the party's slideshow plays, chosen by the regia: everything
    /// (<see cref="PartySlideshowSources.Mixed"/>, the default — media sent
    /// before the party interleaved in proportion with the party's own), only
    /// what was sent before, or only the party's own.
    /// </summary>
    public string SlideshowSource { get; set; } = PartySlideshowSources.Mixed;

    public bool GameEnabled { get; set; }

    /// <summary>
    /// When a DISPLAY last read this party's game.
    ///
    /// It lives on the link rather than on the game session because a
    /// television is watching before there is a game to watch, and because a
    /// read of game state must never create game state.
    ///
    /// Only a client that SAYS it is a display stamps this — the stage sends
    /// `?display=1` — rather than the server guessing from the absence of a
    /// guest cookie, which a guest who has not joined would also satisfy.
    /// Claiming it is a television is not a capability: it grants nothing, and
    /// it is the only way the answer can be honest.
    /// </summary>
    public DateTime? LastDisplaySeenAt { get; set; }
    public int MinChallengeIntervalSeconds { get; set; } = PartyChallengeDefaults.MinIntervalSeconds;
    public int MaxChallengeIntervalSeconds { get; set; } = PartyChallengeDefaults.MaxIntervalSeconds;

    /// <summary>
    /// Whether guests may say which activities they would LIKE to see, before
    /// the match begins.
    ///
    /// <para>Off by default, which is what every party written before this
    /// column meant: the deck is the host's alone. Switching it on opens the
    /// pre-game preference surface and nothing else — the preferences are
    /// ADVISORY. They pick no activity, interrupt no slideshow, enter no
    /// yes/no result and move no phase. What they do is tell the host what the
    /// room wants, in the control room, while the host plans.</para>
    /// </summary>
    public bool PriorityVotingEnabled { get; set; }

    /// <summary>
    /// How many activities ONE guest may put a preference on. Shared with the
    /// retired interval-driven vote, which spent the same budget through the
    /// same participant counter — reusing it is what keeps this from becoming a
    /// third voting system.
    /// </summary>
    public int VotesPerGuest { get; set; } = PartyChallengeDefaults.VotesPerGuest;
    public int? MaxChallengesPerSession { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    // Set when party mode is turned off (or superseded by a re-enable). A
    // revoked link never grants access again.
    public DateTime? RevokedAt { get; set; }

    // Optional hard expiry. Null in the basic slice (no expiry).
    public DateTime? ExpiresAt { get; set; }

    // Who enabled it (owner or, in future, a delegated user). Owner-scoped.
    public Guid? CreatedByUserId { get; set; }
}

public static class PartyChallengeDefaults
{
    public const int MinIntervalSeconds = 300;
    public const int MaxIntervalSeconds = 540;
    public const int VotesPerGuest = 3;
    public const int MinAllowedIntervalSeconds = 30;
    public const int MaxAllowedIntervalSeconds = 86_400;
    public const int MinVotesPerGuest = 1;
    public const int MaxVotesPerGuest = 20;
    public const int MaxMaxChallengesPerSession = 100;

    public static bool IsValid(int min, int max, int votes, int? sessionMax) =>
        min >= MinAllowedIntervalSeconds && max <= MaxAllowedIntervalSeconds
        && max >= min && votes is >= MinVotesPerGuest and <= MaxVotesPerGuest
        && (sessionMax is null || sessionMax is >= 1 and <= MaxMaxChallengesPerSession);
}

// Defaults and validated ranges for the owner-configurable party slideshow and
// quota settings. Kept beside the entity so the API validator, the owner UI
// contract and the TV timing all quote ONE set of numbers.
public static class PartySlideshowDefaults
{
    public const int PhotoSeconds = 9;
    public const int MinPhotoSeconds = 3;
    public const int MaxPhotoSeconds = 60;

    public const int MaxVideoSeconds = 60;
    public const int MinMaxVideoSeconds = 5;
    public const int MaxMaxVideoSeconds = 600;

    // 0 = unlimited on both quotas; the upper bound only stops absurd input.
    public const int MinQuota = 0;
    public const int MaxQuota = 10_000;

    public static bool IsValidPhotoSeconds(int value)
        => value >= MinPhotoSeconds && value <= MaxPhotoSeconds;

    public static bool IsValidMaxVideoSeconds(int value)
        => value >= MinMaxVideoSeconds && value <= MaxMaxVideoSeconds;

    public static bool IsValidQuota(int value)
        => value >= MinQuota && value <= MaxQuota;
}

public static class PartySlideshowSources
{
    /// <summary>Both pools, interleaved in proportion to their sizes.</summary>
    public const string Mixed = "mixed";

    /// <summary>Only media in the party's "sent before" subalbum.</summary>
    public const string PreSubmitted = "presubmitted";

    /// <summary>Only the party's own media, everything else in the album.</summary>
    public const string Live = "live";

    public static bool IsKnown(string? value) => value is Mixed or PreSubmitted or Live;
}
