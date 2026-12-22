import type { PhotoTextLayout } from './photoText.ts';
// Party: owner settings, guest-media moderation and message moderation
// (§30-§37).
//
// Three things live here that a client must not decide for itself:
//
//   1. THE VALIDATION RANGES. §33/§34 are explicit that these must not be
//      duplicated in a UI file. The server is still the validator; these let a
//      client refuse a bad value before a round-trip, and — the part that
//      matters — let both clients refuse the SAME values.
//   2. THE MESSAGE TRANSITION MATRIX. Which actions a message admits follows
//      from its state, and the rules were previously inlined in the web's JSX.
//      A second client recreating them from the markup is how two surfaces come
//      to offer different buttons for the same message.
//   3. THE ROUTES AND PAYLOADS.
//
// Guest-MEDIA moderation and MESSAGE moderation are kept apart on purpose
// (§35). They are separate domains with separate states; merging them into one
// artificial state machine would make every future change to either one a
// change to both.

import { QueryBuilder, type QueryParams } from './query.ts';

// ── Owner-side status ──────────────────────────────────────────────────────

export interface AlbumPartyStatus {
  albumId: string;
  /** The Party this album is the `main` media source of, once one exists.
   * Null before party mode has ever been enabled here. It is the owner's own
   * party id on an owner-authenticated route — never a public capability, and
   * never a token. Optional for a backend that predates the Party root. */
  partyId?: string | null;
  /** Reported, never required. Party and Show-on-TV are independent
   * publication decisions: a party can run with no television in the room. */
  showOnTv: boolean;
  partyMode: boolean;
  /** Relative public landing URL while party mode is active, else null.
   * NEVER a token hash. A client prepends its own origin. */
  partyUrl: string | null;
  uploadEnabled: boolean;
  /** Relative public upload URL — a SEPARATE token from partyUrl. */
  uploadUrl: string | null;
  /** New guest uploads wait for approval before appearing publicly. */
  requireUploadApproval: boolean;
  /** New guest MESSAGES wait for approval. Independent of the upload flag. */
  requireMessageApproval: boolean;
  photoSlideSeconds: number;
  maxVideoSlideSeconds: number;
  /** 0 means unlimited. */
  maxPhotoUploadsPerParticipant: number;
  maxVideoUploadsPerParticipant: number;
  /** 0 means unlimited. Optional for a backend that predates the quota. */
  maxMessagesPerParticipant?: number;
  maxGuestbookEntriesPerParticipant?: number;
  // Optional for rolling compatibility with a pre-game backend.
  gameEnabled?: boolean;
  minChallengeIntervalSeconds?: number;
  maxChallengeIntervalSeconds?: number;
  /** How many activities ONE guest may put a pre-game preference on. */
  votesPerGuest?: number;
  maxChallengesPerSession?: number | null;
  /** Whether the guests are asked which activities they would like to see,
   * before the match starts. Off by default, and advisory: the preferences
   * inform the host's planning and choose nothing by themselves. Optional for
   * a backend that predates them. */
  priorityVotingEnabled?: boolean;
  /** Whether this party takes MESSAGES FOR THE SLIDESHOW at all — a different
   * question from `requireMessageApproval`, which is about what one becomes.
   * Optional for a backend that predates the switch, and absent means TRUE:
   * every party written before it took greetings. */
  slideshowMessagesEnabled?: boolean;
  /** Whether this party keeps a GUEST BOOK. Opt-in, so absent means false. */
  guestbookEnabled?: boolean;
  /** New dedications wait for approval before appearing in the book.
   * Independent of the other two approval flags. */
  requireGuestbookApproval?: boolean;
}

/**
 * THE THREE CONTRIBUTIONS, read out of a status with the server's own
 * defaults filled in.
 *
 * Photographs are `uploadEnabled` — the switch that already existed, and no
 * second one was invented for them. The other two are optional on the wire, so
 * this is where "absent means greetings are on, and the book is not" is stated
 * once instead of at every call site.
 */
export interface PartyContributionSettings {
  uploadEnabled: boolean;
  requireUploadApproval: boolean;
  slideshowMessagesEnabled: boolean;
  requireMessageApproval: boolean;
  guestbookEnabled: boolean;
  requireGuestbookApproval: boolean;
}

export function contributionSettingsFromStatus(
  status: Pick<
    AlbumPartyStatus,
    | 'uploadEnabled'
    | 'requireUploadApproval'
    | 'requireMessageApproval'
    | 'slideshowMessagesEnabled'
    | 'guestbookEnabled'
    | 'requireGuestbookApproval'
  >,
): PartyContributionSettings {
  return {
    uploadEnabled: status.uploadEnabled,
    requireUploadApproval: status.requireUploadApproval,
    // ABSENT MEANS TRUE, and only here. A backend that predates the switch
    // takes greetings, and a client that read `undefined` as `false` would
    // draw an off switch over a party that is on.
    slideshowMessagesEnabled: status.slideshowMessagesEnabled ?? true,
    requireMessageApproval: status.requireMessageApproval,
    guestbookEnabled: status.guestbookEnabled ?? false,
    requireGuestbookApproval: status.requireGuestbookApproval ?? false,
  };
}

// ── Validation ranges (§33, §34) ───────────────────────────────────────────

export const PARTY_SLIDESHOW_RANGES = {
  photoSeconds: { min: 3, max: 60 },
  maxVideoSeconds: { min: 5, max: 600 },
  quota: { min: 0, max: 10000 },
} as const;

export const PARTY_GAME_RANGES = {
  intervalSeconds: { min: 30, max: 86400 },
  votes: { min: 1, max: 20 },
  maxPerSession: { min: 1, max: 100 },
} as const;

export interface NumericRange { min: number; max: number; }

export function isWithinRange(value: number, range: NumericRange): boolean {
  return Number.isFinite(value) && value >= range.min && value <= range.max;
}

/** Pull a value inside its range. For steppers and sliders, not for hiding a
 * server rejection: an out-of-range value the user TYPED should be refused
 * visibly, not silently corrected. */
export function clampToRange(value: number, range: NumericRange): number {
  if (!Number.isFinite(value)) return range.min;
  return Math.min(range.max, Math.max(range.min, value));
}

export interface PartySlideshowSettings {
  photoSlideSeconds: number;
  maxVideoSlideSeconds: number;
  maxPhotoUploadsPerParticipant: number;
  maxVideoUploadsPerParticipant: number;
  /** Greetings one guest may send. 0 is unlimited, like the media quotas. */
  maxMessagesPerParticipant: number;
  /**
   * Dedications one guest may write in the book. Its own budget and not a
   * share of the greetings': a message is read out once during the evening and
   * a dedication is kept, so a host sets the two apart.
   */
  maxGuestbookEntriesPerParticipant: number;
}

/** Every field that is out of range, so a form can mark them all at once
 * rather than one per round-trip. Empty means the server will accept it. */
export function invalidSlideshowFields(s: PartySlideshowSettings): string[] {
  const bad: string[] = [];
  if (!isWithinRange(s.photoSlideSeconds, PARTY_SLIDESHOW_RANGES.photoSeconds)) {
    bad.push('photoSlideSeconds');
  }
  if (!isWithinRange(s.maxVideoSlideSeconds, PARTY_SLIDESHOW_RANGES.maxVideoSeconds)) {
    bad.push('maxVideoSlideSeconds');
  }
  if (!isWithinRange(s.maxPhotoUploadsPerParticipant, PARTY_SLIDESHOW_RANGES.quota)) {
    bad.push('maxPhotoUploadsPerParticipant');
  }
  if (!isWithinRange(s.maxVideoUploadsPerParticipant, PARTY_SLIDESHOW_RANGES.quota)) {
    bad.push('maxVideoUploadsPerParticipant');
  }
  if (!isWithinRange(s.maxMessagesPerParticipant, PARTY_SLIDESHOW_RANGES.quota)) {
    bad.push('maxMessagesPerParticipant');
  }
  if (!isWithinRange(s.maxGuestbookEntriesPerParticipant, PARTY_SLIDESHOW_RANGES.quota)) {
    bad.push('maxGuestbookEntriesPerParticipant');
  }
  return bad;
}

export interface PartyGameSettings {
  gameEnabled: boolean;
  minChallengeIntervalSeconds: number;
  maxChallengeIntervalSeconds: number;
  votesPerGuest: number;
  /** null means no cap for the session. */
  maxChallengesPerSession: number | null;
  /** Whether the guests are asked which activities they would like to see.
   * Omitted means unchanged, so a client that predates pre-game preferences
   * cannot switch them off by saving the rest of the form. */
  priorityVotingEnabled?: boolean;
}

export function invalidGameFields(s: PartyGameSettings): string[] {
  const bad: string[] = [];
  if (!isWithinRange(s.minChallengeIntervalSeconds, PARTY_GAME_RANGES.intervalSeconds)) {
    bad.push('minChallengeIntervalSeconds');
  }
  if (!isWithinRange(s.maxChallengeIntervalSeconds, PARTY_GAME_RANGES.intervalSeconds)) {
    bad.push('maxChallengeIntervalSeconds');
  }
  // An inverted interval is in range field-by-field and still nonsense.
  if (s.minChallengeIntervalSeconds > s.maxChallengeIntervalSeconds) {
    bad.push('maxChallengeIntervalSeconds');
  }
  if (!isWithinRange(s.votesPerGuest, PARTY_GAME_RANGES.votes)) bad.push('votesPerGuest');
  if (
    s.maxChallengesPerSession !== null
    && !isWithinRange(s.maxChallengesPerSession, PARTY_GAME_RANGES.maxPerSession)
  ) {
    bad.push('maxChallengesPerSession');
  }
  return bad;
}

// ── The settings PATCH payload ─────────────────────────────────────────────

/**
 * THE wire body for PATCH /api/albums/{id}/party-settings.
 *
 * `enabled` is the MASTER SWITCH and is REQUIRED. On the server it is a
 * non-nullable bool, so a body that omits it deserialises to `false` and
 * DISABLES the party — revoking every public link. A sub-toggle that forgot to
 * carry it would therefore turn the party off while claiming to change guest
 * uploads, which is why this type has no optional `enabled`.
 */
export interface PartySettingsPatch {
  enabled: boolean;
  uploadEnabled?: boolean;
  requireUploadApproval?: boolean;
  requireMessageApproval?: boolean;
}

/**
 * Build a settings patch from the CURRENT status plus the one thing being
 * changed.
 *
 * `enabled` always comes from `current.partyMode` unless the caller is
 * explicitly changing it. It is never derived from `uploadEnabled` or from an
 * approval flag: those are sub-switches of a running party, and inferring the
 * master switch from one of them is exactly the mistake this builder exists to
 * make impossible.
 */
export function partySettingsPatch(
  current: Pick<AlbumPartyStatus, 'partyMode'>,
  changes: Partial<{
    enabled: boolean;
    uploadEnabled: boolean;
    requireUploadApproval: boolean;
    requireMessageApproval: boolean;
  }> = {},
): PartySettingsPatch {
  const patch: PartySettingsPatch = {
    enabled: changes.enabled ?? current.partyMode,
  };
  if (changes.uploadEnabled !== undefined) patch.uploadEnabled = changes.uploadEnabled;
  if (changes.requireUploadApproval !== undefined) {
    patch.requireUploadApproval = changes.requireUploadApproval;
  }
  if (changes.requireMessageApproval !== undefined) {
    patch.requireMessageApproval = changes.requireMessageApproval;
  }
  return patch;
}

/**
 * THE wire body for PATCH /api/albums/{id}/party-contributions.
 *
 * Every field is optional and omitted means UNCHANGED — which is the opposite
 * of `PartySettingsPatch` above, and deliberately so. That one carries a
 * MASTER switch whose absence would turn the party off; this one carries six
 * independent sub-switches, and a client that knows about two of them must not
 * be able to close the guest book by saving the form it does know about.
 */
export interface PartyContributionsPatch {
  uploadEnabled?: boolean;
  requireUploadApproval?: boolean;
  slideshowMessagesEnabled?: boolean;
  requireMessageApproval?: boolean;
  guestbookEnabled?: boolean;
  requireGuestbookApproval?: boolean;
}

/**
 * The patch for the ONE switch being changed, and nothing else.
 *
 * Sending the whole current state back would work until two people configured
 * one party at once, at which point the second save would quietly restore
 * whatever the first had changed. So only what moved travels.
 */
export function partyContributionsPatch(
  changes: PartyContributionsPatch,
): PartyContributionsPatch {
  const patch: PartyContributionsPatch = {};
  for (const key of [
    'uploadEnabled',
    'requireUploadApproval',
    'slideshowMessagesEnabled',
    'requireMessageApproval',
    'guestbookEnabled',
    'requireGuestbookApproval',
  ] as const) {
    if (changes[key] !== undefined) patch[key] = changes[key];
  }
  return patch;
}

// ── The guest book ─────────────────────────────────────────────────────────
//
// A SEPARATE resource from the greetings above, and the types say so: nothing
// here extends PartyMessage. The moderation STATUS vocabulary is shared,
// because "what can happen to something a guest left" has one answer.
//
// A memory is COMPLETE: the photograph's address and shape, its framing, and
// the template and version it was published with. Any client — the web page
// today, a television later — draws it from this alone. Nothing in it is a
// pixel, and its URL is built by the server for whoever asked.

/** The server's limits, quoted by the composer's counter and its validator. */
export const PARTY_GUESTBOOK_LIMITS = {
  maxAuthorDisplayNameLength: 80,
  maxBodyLength: 1000,
} as const;

/**
 * The designs a memory may be published with. The client names one; the
 * SERVER decides its version (PartyGuestbookTemplates), so a later redesign
 * never changes a memory already in a book.
 */
export const PARTY_GUESTBOOK_TEMPLATE_KEYS = ['nubarca', 'polaroid', 'editorial', 'celebration'] as const;
export type PartyGuestbookTemplateKey = (typeof PARTY_GUESTBOOK_TEMPLATE_KEYS)[number];

/** The design a new memory starts with. */
export const DEFAULT_PARTY_GUESTBOOK_TEMPLATE: PartyGuestbookTemplateKey = 'nubarca';

/**
 * The framing's limits — the shared photo placement's own: centre as
 * fractions of the photograph, magnification up to 4. The LOWEST zoom is not a
 * constant: it is the photograph's contain zoom in its template's frame
 * (`containZoom` in photoPlacement.ts), where the whole photograph shows. The
 * server refuses anything outside them.
 */
export const PARTY_GUESTBOOK_CROP_LIMITS = { maxZoom: 4 } as const;

export type PartyGuestbookOrientation = 'portrait' | 'landscape' | 'square';

/**
 * A memory's `crop` on the wire. Named for what it was; it is the shared
 * PhotoPlacement (zoom 1 covers the frame, down to contain shows the whole
 * photograph on the template's photo well). The field keeps its name so no
 * stored memory and no client changes shape.
 */
export interface PartyGuestbookCrop {
  centerX: number;
  centerY: number;
  zoom: number;
}

export interface PartyGuestbookMedia {
  /** A derived, metadata-free preview, on the capability that asked. */
  url: string;
  /** The photograph's DISPLAY size, after its EXIF orientation. */
  width: number;
  height: number;
  orientation: PartyGuestbookOrientation;
  crop: PartyGuestbookCrop;
  textLayout?: PhotoTextLayout | null;
}

/** One memory as a GUEST reads it. No status: a guest only ever receives
 * entries that are in the book. */
export interface PartyGuestbookEntry {
  id: string;
  /** The signature. Always present: a memory is signed. */
  authorDisplayName: string;
  /** PLAIN TEXT that keeps its paragraphs (LF only). Render as text — never
   * through a markup or URI interpreter. */
  body: string;
  createdAt: string;
  /** `version` is the one the memory was published with; draw THAT one. */
  template: { key: string; version: number };
  media: PartyGuestbookMedia;
  textLayout?: PhotoTextLayout | null;
}

export interface PartyGuestbookPage {
  printUrl?: string | null;
  entries: PartyGuestbookEntry[];
  /** Whether a memory may be ADDED right now. Reading and writing are
   * different questions: the book outlives the party, and nothing new goes
   * into it once the party is over. */
  canWrite: boolean;
  maxAuthorDisplayNameLength: number;
  maxBodyLength: number;
  /** Memories this guest has left, or null when the host set no limit —
   * said before somebody composes one the server would refuse. */
  remaining?: number | null;
  /**
   * Whose memories `entries` holds. `mine` while the party is live and the
   * regia has not opened the book to the room: a guest then reads only what
   * THEY wrote. `all` otherwise. Absent from a server that predates it, which
   * meant `all`.
   */
  scope?: PartyGuestbookScope;
}

export type PartyGuestbookScope = 'all' | 'mine';

/** A photograph a guest may choose: one of the main album's, never a video. */
export interface PartyGuestbookPhoto {
  id: string;
  thumbnailUrl: string;
  previewUrl: string;
  width: number;
  height: number;
  orientation: PartyGuestbookOrientation;
}

export interface PartyGuestbookPhotos {
  photos: PartyGuestbookPhoto[];
}

/** What a guest publishes. Everything else — the party, its album, the file,
 * the blob, the template's version — is the server's to resolve. */
export interface PartyGuestbookSubmissionRequest {
  sourceMediaItemId: string;
  authorDisplayName: string;
  body: string;
  templateKey: PartyGuestbookTemplateKey;
  crop: PartyGuestbookCrop;
  textLayout?: PhotoTextLayout | null;
}

/**
 * The refusals a composer has to tell apart, by what the guest can do next:
 * choose another photograph, fix a field, or stop because the book will take
 * nothing more. Anything else is transient and worth retrying.
 */
export const PARTY_GUESTBOOK_PHOTO_ERRORS = [
  'guestbook_photo_unavailable',
  'guestbook_photo_not_image',
  'guestbook_photo_required',
] as const;
export const PARTY_GUESTBOOK_FIELD_ERRORS = [
  'guestbook_invalid_author',
  'guestbook_invalid_body',
  'guestbook_invalid_template',
  'guestbook_invalid_text_layout',
  'guestbook_invalid_crop',
] as const;
export const PARTY_GUESTBOOK_CLOSED_ERRORS = ['guestbook_disabled', 'guestbook_limit_reached'] as const;

export type PartyGuestbookRefusal = 'photo' | 'field' | 'closed' | 'transient';

/** Which of the four a refusal is, from its stable machine code. */
export function partyGuestbookRefusal(code: string | null | undefined): PartyGuestbookRefusal {
  if (!code) return 'transient';
  if ((PARTY_GUESTBOOK_PHOTO_ERRORS as readonly string[]).includes(code)) return 'photo';
  if ((PARTY_GUESTBOOK_FIELD_ERRORS as readonly string[]).includes(code)) return 'field';
  if ((PARTY_GUESTBOOK_CLOSED_ERRORS as readonly string[]).includes(code)) return 'closed';
  return 'transient';
}

/** One memory as a MANAGER reads it — with its moderation state. */
export interface PartyGuestbookManagedEntry {
  id: string;
  authorDisplayName: string;
  body: string;
  status: PartyMessageStatus;
  createdAt: string;
  moderatedAt: string | null;
  template: { key: string; version: number };
  media: PartyGuestbookMedia;
  textLayout?: PhotoTextLayout | null;
}

export interface PartyGuestbookManagerList {
  partyId: string;
  guestbookEnabled: boolean;
  requireGuestbookApproval: boolean;
  /** False for a DELEGATE, who moderates the book and does not decide whether
   * there is one. The SERVER enforces it; this only decides what to draw. */
  isOwner: boolean;
  entries: PartyGuestbookManagedEntry[];
}

// ── Game defaults ──────────────────────────────────────────────────────────

/**
 * The server's own defaults, so a client filling a form for an album whose
 * game has never been configured offers what the server would have used.
 * Inventing softer numbers locally is how two clients come to disagree about
 * an unset value.
 */
export const PARTY_GAME_DEFAULTS = {
  minChallengeIntervalSeconds: 300,
  maxChallengeIntervalSeconds: 540,
  votesPerGuest: 3,
  maxChallengesPerSession: null,
} as const;

/** Read the game settings out of a status, filling unset fields with the
 * SERVER defaults rather than with numbers a client made up. */
export function gameSettingsFromStatus(status: AlbumPartyStatus): PartyGameSettings {
  return {
    gameEnabled: status.gameEnabled ?? false,
    minChallengeIntervalSeconds:
      status.minChallengeIntervalSeconds ?? PARTY_GAME_DEFAULTS.minChallengeIntervalSeconds,
    maxChallengeIntervalSeconds:
      status.maxChallengeIntervalSeconds ?? PARTY_GAME_DEFAULTS.maxChallengeIntervalSeconds,
    votesPerGuest: status.votesPerGuest ?? PARTY_GAME_DEFAULTS.votesPerGuest,
    maxChallengesPerSession:
      status.maxChallengesPerSession ?? PARTY_GAME_DEFAULTS.maxChallengesPerSession,
  };
}

/** The slideshow settings a status carries. Always present on the wire, so
 * there are no defaults to invent here. */
export function slideshowSettingsFromStatus(status: AlbumPartyStatus): PartySlideshowSettings {
  return {
    photoSlideSeconds: status.photoSlideSeconds,
    maxVideoSlideSeconds: status.maxVideoSlideSeconds,
    maxPhotoUploadsPerParticipant: status.maxPhotoUploadsPerParticipant,
    maxVideoUploadsPerParticipant: status.maxVideoUploadsPerParticipant,
    // A backend that predates the quota reports nothing, which reads as the
    // unlimited it in fact was.
    maxMessagesPerParticipant: status.maxMessagesPerParticipant ?? 0,
    maxGuestbookEntriesPerParticipant: status.maxGuestbookEntriesPerParticipant ?? 0,
  };
}

// ── Guest MEDIA moderation (§35) ───────────────────────────────────────────
// A separate domain from messages. Same album, different state machine.

export type PartyUploadStatus =
  | 'approved' | 'pending' | 'hidden' | 'rejected' | 'removed_from_album';

export interface PartyUploadItem {
  fileItemId: string;
  name: string;
  mediaType: 'image' | 'video';
  status: PartyUploadStatus;
  /** Owner-auth thumbnail path. Never a storage key. */
  thumbnailUrl: string;
  uploadedAt: string;
  moderatedAt: string | null;
  /** Sent from the invitation before the party. Absent from older servers. */
  isPreSubmission?: boolean;
  /** The personal invitation's own label, when it was sent from one (owner-private). */
  invitationLabel?: string | null;
}

export interface PartyUploadList {
  albumId: string;
  requireUploadApproval: boolean;
  items: PartyUploadItem[];
}

// ── MESSAGE moderation (§36) ───────────────────────────────────────────────

export type PartyMessageStatus = 'pending' | 'visible' | 'hidden' | 'rejected';

export type PartyMessageAction =
  | 'approve' | 'reject' | 'hide' | 'restore' | 'promote-hero' | 'demote-hero';

export interface PartyMessage {
  id: string;
  /** The name the guest typed, or null when they signed nothing. Never an
   * empty string, so a UI has one case to handle. */
  displayName: string | null;
  /** PLAIN TEXT. Render as text — never through a markup or URI interpreter. */
  text: string;
  status: PartyMessageStatus;
  createdAt: string;
  moderatedAt: string | null;
  isHero: boolean;
  heroPromotedAt: string | null;
}

export interface PartyMessageList {
  albumId: string;
  /** False when no party is running: the queue is empty because there is no
   * event, not because nobody has written anything. */
  partyActive: boolean;
  requireMessageApproval: boolean;
  /** False for a DELEGATE. A delegate moderates messages and never sees the
   * owner-only party settings — though the SERVER, not this flag, enforces it
   * (§37: the delegation is narrow, and a client flag is not the boundary). */
  isOwner: boolean;
  items: PartyMessage[];
  /** Whether the party is still TAKING greetings. The queue is reachable
   * either way — closing a channel never locks anyone out of the queue it
   * filled — so this is what lets the surface say "none of this is being
   * shown". Absent means true, like everywhere else. */
  slideshowMessagesEnabled?: boolean;
}

/**
 * The minimal shape the transition matrix needs. A full PartyMessage satisfies
 * it structurally, and so does a list row that carries only these two fields —
 * the matrix has no business requiring the text of a message to decide what may
 * be done to it.
 */
export interface PartyMessageModeration {
  status: PartyMessageStatus;
  isHero: boolean;
}

/**
 * Which actions this message admits, in display order.
 *
 * THE TRANSITION MATRIX, in one place. It used to be a set of conditions
 * inlined in the web's markup, which is not somewhere a second client can read
 * it — so a phone would have had to infer the rules from the buttons, and the
 * two surfaces would drift the first time either changed.
 *
 * Hero is offered only on a LIVE message, matching the server, which refuses
 * to promote anything not currently visible. The server remains the authority:
 * this decides what to OFFER, never what is permitted.
 */
export function partyMessageActions(message: PartyMessageModeration): PartyMessageAction[] {
  const actions: PartyMessageAction[] = [];
  if (message.status === 'pending') actions.push('approve', 'reject');
  if (message.status === 'visible') actions.push('hide');
  if (message.status === 'hidden' || message.status === 'rejected') actions.push('restore');
  if (message.status === 'visible' && !message.isHero) actions.push('promote-hero');
  if (message.isHero) actions.push('demote-hero');
  return actions;
}

/** Whether an action may be offered for this message. */
export function isPartyMessageActionAllowed(
  message: PartyMessageModeration,
  action: PartyMessageAction,
): boolean {
  return partyMessageActions(message).includes(action);
}

/** Actions that destroy visibility, so a client can confirm before running one. */
export const DESTRUCTIVE_PARTY_MESSAGE_ACTIONS: readonly PartyMessageAction[] =
  ['reject', 'hide'];

// ── Routes and payloads (§43) ──────────────────────────────────────────────

export function albumPartyStatusPath(albumId: string): string {
  return `/api/albums/${albumId}/party-settings`;
}
export function albumPartySlideshowPath(albumId: string): string {
  return `/api/albums/${albumId}/party-slideshow-settings`;
}
export function albumPartyGamePath(albumId: string): string {
  return `/api/albums/${albumId}/party-game-settings`;
}
export function albumPartyUploadsPath(albumId: string): string {
  return `/api/albums/${albumId}/party-uploads`;
}
export function albumPartyUploadActionPath(
  albumId: string,
  uploadId: string,
  action: string,
): string {
  return `${albumPartyUploadsPath(albumId)}/${uploadId}/${action}`;
}
export function albumPartyMessagesPath(albumId: string): string {
  return `/api/albums/${albumId}/party-messages`;
}
export function albumPartyMessageActionPath(
  albumId: string,
  messageId: string,
  action: PartyMessageAction,
): string {
  return `${albumPartyMessagesPath(albumId)}/${messageId}/${action}`;
}

/** The public guest URL, built from a client's own origin (§32). The server
 * returns a RELATIVE url and never a token hash; a client must not mint one. */
export function partyGuestUrl(origin: string, partyUrl: string | null): string | null {
  if (partyUrl === null || partyUrl.length === 0) return null;
  return `${origin.replace(/\/+$/, '')}${partyUrl}`;
}

export function partyMessagesQueryToParams(input: { includeHidden?: boolean }): QueryParams {
  const b = new QueryBuilder();
  b.setBool('includeHidden', input.includeHidden);
  return b.build();
}

// --- THE GUEST BOOK, LIVE ---
//
// Two decisions the regia makes about the book while the party is happening:
// whether the room may READ it on their phones, and whether it is on the
// party's TELEVISION. Neither touches who may write in it. The server answers
// every question here, including which commands are legal right now; a client
// renders that answer and never derives it from the flags.

/** The four commands, each the inverse of another. */
export const PARTY_GUESTBOOK_LIVE_COMMANDS = [
  'enable_viewing',
  'disable_viewing',
  'show_on_tv',
  'return_to_slideshow',
] as const;
export type PartyGuestbookLiveCommand = (typeof PARTY_GUESTBOOK_LIVE_COMMANDS)[number];

/**
 * What a television assigned to a party is told to show. ONE answer at any
 * moment, decided by the server: the game and the guest book never share it.
 */
export type PartyTvPresentation = 'slideshow' | 'game' | 'guestbook' | 'unavailable';

/** Why "show on TV" is not offered right now. */
export type PartyGuestbookTvUnavailableReason =
  | 'party_not_live'
  | 'guestbook_not_available'
  | 'game_active'
  | 'guestbook_empty';

export interface PartyGuestbookLiveControl {
  /** Quoted back by every command. */
  version: number;
  /** The room may read the whole book. */
  viewingEnabled: boolean;
  /** The regia ASKED for the book on the television… */
  tvActive: boolean;
  /** …and this is what a paired television is actually told to show. The two
   * can differ (an emptied book yields to the slideshow): follow this one. */
  tvPresentation: PartyTvPresentation;
  visibleEntries: number;
  pendingEntries: number;
  /** Decided by the server for THIS caller, now. */
  availableCommands: PartyGuestbookLiveCommand[];
  tvUnavailableReason: PartyGuestbookTvUnavailableReason | null;
  partyLive: boolean;
  guestbookEnabled: boolean;
}

/** The stable machine codes of a refused command. */
export type PartyGuestbookLiveRefusalCode =
  | 'party_not_live'
  | 'guestbook_not_available'
  | 'guestbook_empty'
  | 'game_active'
  | 'version_conflict'
  | 'illegal_transition'
  | 'forbidden'
  | 'not_found';

/** A refusal carries the state it was measured against, when there is one. */
export interface PartyGuestbookLiveRefusalBody {
  code: PartyGuestbookLiveRefusalCode;
  control: PartyGuestbookLiveControl | null;
}

