import type { PhotoTextLayout } from "@nubarca/contracts";
import { api, ApiError } from './client';
import type { OwnerPhotoPrintAccepted, OwnerPhotoPrintError } from './printStations';
import type {
  AlbumPartyStatus,
  GuestDirectoryPage,
  GuestDirectoryQuery,
  InvitationShareRequest,
  InvitationShareResult,
  PartyGuestList,
  PartyGuestListMinimal,
  PartyInvitationGroupDetail,
  PartyInvitationGroupWrite,
  PartyInvitationSendMinimal,
  PartyInvitationView,
  PartyContributionsPatch,
  PartyGuestbookEntry,
  PartyGuestbookLiveCommand,
  PartyGuestbookLiveControl,
  PartyGuestbookLiveRefusalBody,
  PartyGuestbookLiveRefusalCode,
  PartyGuestbookManagerList,
  PartyGuestbookPage,
  PartyGuestbookPhotos,
  PartyGuestbookSubmissionRequest,
  PartyMessageAction,
  PartyMessageList,
  PartyRsvpQuestion,
  PartyRsvpQuestionWrite,
  PartyRsvpWrite,
  PartyUploadList,
} from '@nubarca/contracts';
import type {
  PartyAttendance,
  PartyAttendanceChange,
  PartyAttendanceOtherGuestCreate,
  PartyAttendanceOtherGuestUpdate,
} from '@nubarca/contracts';
import {
  PREFER_RETURN_MINIMAL,
  partyContributionsPatch,
  partyGuestDirectoryQueryPath,
  partyInvitationGroupDetailPath,
  partyInvitationSharePath,
} from '@nubarca/contracts';
import {
  partyAttendanceGuestPath,
  partyAttendanceOtherGuestPath,
  partyAttendanceOtherGuestsPath,
  partyAttendancePath,
  partyInvitationAttendanceGuestPath,
} from '@nubarca/contracts';
import {
  partyGuestListPath,
  partyInvitationGroupActionPath,
  partyInvitationGroupPath,
  partyInvitationGroupsPath,
  partyInvitationPath,
  partyInvitationRsvpPath,
  partyRsvpQuestionOrderPath,
  partyRsvpQuestionPath,
  partyRsvpQuestionsPath,
} from '@nubarca/contracts';

// Web TRANSPORT for Party. The DTOs, the validation RANGES and the message
// transition matrix are canonical in @nubarca/contracts, shared with the phone
// (§33, §34, §36) — the transition rules in particular used to live inlined in
// this app's JSX, which is not somewhere a second client can read them.
// Everything is re-exported under its existing name, so every web call site is
// unchanged.

export type {
  AlbumPartyStatus,
  PartyContributionSettings,
  PartyContributionsPatch,
  PartyGameSettings,
  PartyGuestbookCrop,
  PartyGuestbookEntry,
  PartyGuestbookManagedEntry,
  PartyGuestbookManagerList,
  PartyGuestbookMedia,
  PartyGuestbookOrientation,
  PartyGuestbookPage,
  PartyGuestbookPhoto,
  PartyGuestbookPhotos,
  PartyGuestbookLiveCommand,
  PartyGuestbookLiveControl,
  PartyGuestbookLiveRefusalBody,
  PartyGuestbookLiveRefusalCode,
  PartyGuestbookRefusal,
  PartyGuestbookScope,
  PartyGuestbookSubmissionRequest,
  PartyGuestbookTemplateKey,
  PartyGuestbookTvUnavailableReason,
  PartyTvPresentation,
  PartyMessage,
  PartyMessageAction,
  PartyMessageList,
  PartyMessageModeration,
  PartyMessageStatus,
  PartySlideshowSettings,
  PartyUploadItem,
  PartyUploadList,
  PartyUploadStatus,
} from '@nubarca/contracts';
export {
  DESTRUCTIVE_PARTY_MESSAGE_ACTIONS,
  PARTY_GAME_RANGES,
  DEFAULT_PARTY_GUESTBOOK_TEMPLATE,
  PARTY_GUESTBOOK_CROP_LIMITS,
  PARTY_GUESTBOOK_LIMITS,
  PARTY_GUESTBOOK_LIVE_COMMANDS,
  PARTY_GUESTBOOK_TEMPLATE_KEYS,
  PARTY_SLIDESHOW_RANGES,
  partyGuestbookRefusal,
  contributionSettingsFromStatus,
  partyContributionsPatch,
  clampToRange,
  invalidGameFields,
  invalidSlideshowFields,
  isPartyMessageActionAllowed,
  partyGuestUrl,
  partyMessageActions,
} from '@nubarca/contracts';

// The guest list and the personal invitation: canonical in @nubarca/contracts,
// re-exported here so a web call site imports one package.
export type {
  InvitationDeliveryChannel,
  InvitationDeliveryStatus,
  InvitationShareChannel,
  PartyGuest,
  PartyGuestList,
  PartyInvitationDelivery,
  PartyInvitationDeliveryKind,
  PartyInvitationDeliveryState,
  PartyInvitationDeliveryView,
  PartyInvitationGroup,
  PartyInvitationGroupWrite,
  PartyInvitationGuest,
  PartyInvitationQuestion,
  PartyInvitationRsvp,
  PartyNamedGuestWrite,
  PartyRsvpAnswer,
  PartyRsvpFormProblem,
  PartyRsvpQuestion,
  PartyRsvpQuestionKind,
  PartyRsvpQuestionWrite,
  PartyRsvpStatus,
  PartyRsvpSummary,
  PartyRsvpWrite,
} from '@nubarca/contracts';
export {
  PARTY_INVITATION_DELIVERY_CHANNELS,
  PARTY_INVITATION_DELIVERY_STATUSES,
  PARTY_INVITATION_LIMITS,
  PARTY_INVITATION_SHARE_CHANNELS,
  PARTY_RSVP_QUESTION_KINDS,
  PARTY_RSVP_STATUSES,
  codePoints,
  isPlausibleEmail,
  normalizeQuestionOptions,
  normalizeText,
  rsvpFormProblems,
} from '@nubarca/contracts';

// Attendance: canonical in @nubarca/contracts as well — the counts' definitions
// and the source vocabulary.
export type {
  PartyAttendance,
  PartyAttendanceChange,
  PartyAttendanceGroup,
  PartyAttendanceGuest,
  PartyAttendanceOtherGuest,
  PartyAttendanceOtherGuestCreate,
  PartyAttendanceOtherGuestUpdate,
  PartyAttendanceSource,
  PartyAttendanceSummary,
} from '@nubarca/contracts';
export {
  PARTY_ATTENDANCE_LIMITS,
  PARTY_ATTENDANCE_SOURCES,
  unexpectedArrivals,
} from '@nubarca/contracts';

// The guest directory and sharing: the host's console, read in pages.
export type {
  GuestDirectoryCounts,
  GuestDirectoryGroupItem,
  GuestDirectoryItem,
  GuestDirectoryOtherItem,
  GuestDirectoryPage,
  GuestDirectoryPerson,
  GuestDirectoryQuery,
  GuestDirectoryState,
  GuestDirectorySummary,
  InvitationLine,
  InvitationLineKind,
  InvitationPrimaryAction,
  InvitationPrimaryLabel,
  InvitationShare,
  InvitationShareRequest,
  InvitationShareResult,
  PartyGuestArrival,
  PartyGuestListMinimal,
  PartyInvitationGroupDetail,
  PartyInvitationHistoryEntry,
} from '@nubarca/contracts';
export {
  GUEST_CONSOLE_PARAMS,
  LEGACY_GUEST_SEARCH_PARAM,
  GUEST_DIRECTORY_LIMITS,
  GUEST_DIRECTORY_STATES,
  guestDirectoryItemKey,
  guestDirectoryStatesFor,
  invitationLine,
  isAttendancePhase,
  isGuestDirectoryState,
  peoplePreview,
  primaryInvitationAction,
  primaryInvitationLabel,
} from '@nubarca/contracts';


// --- The Party ROOT (owner, normal user auth) ---
//
// Only what the root itself owns: the host's parties, one party's own data,
// where it draws its media from, and its lifecycle. Everything a party is
// CONFIGURED with — contributions, moderation, slideshow, games, printing —
// keeps using the album-scoped functions below with the party's `mainAlbumId`.
// There is no Party V2 client, because there is no Party V2 backend.

/** One album a party draws on. `role` is `main` in this release. */
export interface PartyMediaSource {
  albumId: string;
  albumName: string;
  role: string;
  sortOrder: number;
}

export type PartyStatus = 'draft' | 'published' | 'live' | 'ended';

export interface Party {
  id: string;
  title: string;
  description: string | null;
  status: PartyStatus;
  /** When the host says it begins. Scheduling: nothing acts on it. */
  eventStartsAt: string | null;
  /** Written by a real transition, never by a clock. */
  liveStartedAt: string | null;
  liveEndedAt: string | null;
  /** A hard stop for guest access, enforced at the public seam. */
  guestAccessExpiresAt: string | null;
  /** Reserved for the post-event library. Nothing reads it yet — no UI. */
  libraryAccessExpiresAt: string | null;
  version: number;
  createdAt: string;
  updatedAt: string;
  mediaSources: PartyMediaSource[];
  /**
   * False once any capability has ever been minted for this party. The main
   * album is fixed from that moment, because guests, greetings, prints and
   * games are scoped to a link that names it.
   */
  canChangeMainMediaSource: boolean;
  /**
   * The invitation's cover as stored, and the owner's own preview of it — an
   * id with no url means the photograph went to Trash or into the Private
   * Vault. Null: the album's chosen cover opens the invitation.
   */
  invitationCoverFileItemId?: string | null;
  invitationCoverUrl?: string | null;
  /** The cover while the party is on. Null: the invitation's cover continues. */
  liveCoverFileItemId?: string | null;
  liveCoverUrl?: string | null;
}

/** What a party card needs, and deliberately nothing else. */
export interface PartySummary {
  id: string;
  title: string;
  status: PartyStatus;
  eventStartsAt: string | null;
  liveStartedAt: string | null;
  liveEndedAt: string | null;
  updatedAt: string;
  mainAlbumId: string | null;
  mainAlbumName: string | null;
}

export function listParties(signal?: AbortSignal): Promise<PartySummary[]> {
  return api<PartySummary[]>('/api/parties', { signal });
}

export function getParty(partyId: string, signal?: AbortSignal): Promise<Party> {
  return api<Party>(`/api/parties/${partyId}`, { signal });
}

// A party begins as a name and a date. No album, no capability, no token, no
// television, no game, no print configuration: the event exists before the
// photographs, and every one of those is a later decision by the host.
export function createParty(
  body: { title: string; description?: string | null; eventStartsAt?: string | null },
  signal?: AbortSignal,
): Promise<Party> {
  return api<Party>('/api/parties', { method: 'POST', json: body, signal });
}

// The party's own DATA, version-checked. It cannot write `status`,
// `liveStartedAt` or `liveEndedAt` — those belong to the transitions below.
export function updateParty(
  partyId: string,
  body: {
    title: string;
    description?: string | null;
    eventStartsAt?: string | null;
    guestAccessExpiresAt?: string | null;
    /** When the MEMORIES stop, which may outlive guest access. */
    libraryAccessExpiresAt?: string | null;
    version: number;
  },
  signal?: AbortSignal,
): Promise<Party> {
  return api<Party>(`/api/parties/${partyId}`, { method: 'PATCH', json: body, signal });
}

// PUT because it states the whole fact — this party's main album is that one.
// Refused with 409 once any capability has existed (`media_source_locked`) or
// when the album already serves another party (`album_already_in_use`).
export function setPartyMainMediaSource(
  partyId: string,
  body: { albumId: string; version: number },
  signal?: AbortSignal,
): Promise<Party> {
  return api<Party>(`/api/parties/${partyId}/media/main`, { method: 'PUT', json: body, signal });
}

/**
 * The party's two covers, stated whole: the invitation's, and the one that
 * takes over while the party is on. null means none chosen — the next cover in
 * line applies. A photograph that is not one of the owner's own images is
 * refused as `invalid_media`; choosing one files it in no album.
 */
export function setPartyCovers(
  partyId: string,
  body: {
    invitationCoverFileItemId: string | null;
    liveCoverFileItemId: string | null;
    version: number;
  },
  signal?: AbortSignal,
): Promise<Party> {
  return api<Party>(`/api/parties/${partyId}/covers`, { method: 'PUT', json: body, signal });
}

/**
 * A party made from another party's CONFIGURATION — the same evening, set up
 * again.
 *
 * It copies decisions and no history. The clone is a Draft with its own album
 * (the same photographs, shared through ordinary membership rows — no byte is
 * duplicated), its own deck, its own settings and brand-new tokens, and none of
 * the guests, preferences, votes, rounds, uploads, greetings, prints,
 * televisions or display grants of the party it was copied from. An omitted
 * title keeps the original's.
 */
export function duplicateParty(
  partyId: string, title?: string, signal?: AbortSignal,
): Promise<Party> {
  return api<Party>(`/api/parties/${partyId}/duplicate`, {
    method: 'POST', json: { title: title ?? null }, signal,
  });
}

// Tearing a party down KEEPS its album. The photographs the guests were allowed
// to see stay; the ones the host never let through go to Trash the ordinary way;
// the party's own rows go with it.
export function tearDownParty(
  partyId: string, version: number, signal?: AbortSignal,
): Promise<void> {
  return api<void>(`/api/parties/${partyId}?version=${version}`, { method: 'DELETE', signal });
}

/** The three lifecycle moves. The caller names an ACTION, never a target state. */
export type PartyLifecycleAction = 'publish' | 'start-live' | 'end-live';

export function transitionParty(
  partyId: string,
  action: PartyLifecycleAction,
  version: number,
  signal?: AbortSignal,
): Promise<Party> {
  return api<Party>(`/api/parties/${partyId}/${action}`, {
    method: 'POST', json: { version }, signal,
  });
}

// --- Owner-side party settings (normal user auth) ---

export function setPartyGameSettings(
  albumId: string,
  settings: {
    gameEnabled: boolean; minChallengeIntervalSeconds: number;
    maxChallengeIntervalSeconds: number; votesPerGuest: number;
    maxChallengesPerSession: number | null;
    // Whether the guests are asked which activities they would like to see,
    // before the match starts, and how many each may pick (`votesPerGuest`).
    // Omitted means unchanged, so a save cannot switch them off by accident.
    priorityVotingEnabled?: boolean;
  },
  signal?: AbortSignal,
): Promise<AlbumPartyStatus> {
  return api<AlbumPartyStatus>(`/api/albums/${albumId}/party-game-settings`, {
    method: 'PATCH', json: settings, signal,
  });
}

// Saves ONLY the four numeric settings. Deliberately a different endpoint from
// setAlbumPartyMode so saving them cannot rotate a token, toggle party/upload,
// or change approval mode as a side effect.
export function setPartySlideshowSettings(
  albumId: string,
  settings: {
    photoSlideSeconds?: number;
    maxVideoSlideSeconds?: number;
    maxPhotoUploadsPerParticipant?: number;
    maxVideoUploadsPerParticipant?: number;
    maxMessagesPerParticipant?: number;
    maxGuestbookEntriesPerParticipant?: number;
  },
  signal?: AbortSignal,
): Promise<AlbumPartyStatus> {
  return api<AlbumPartyStatus>(`/api/albums/${albumId}/party-slideshow-settings`, {
    method: 'PATCH',
    json: settings,
    signal,
  });
}

/**
 * WHICH CONTRIBUTIONS THIS PARTY TAKES — photographs, greetings for the
 * slideshow, the guest book — and the approval mode of each.
 *
 * A different endpoint from `setAlbumPartyMode` on purpose: none of these six
 * switches may rotate a token, publish a draft or move the party's lifecycle,
 * and a route that cannot do those things is easier to trust than a body that
 * promises not to. Only what CHANGED is sent; omitted means unchanged.
 */
export function setPartyContributionSettings(
  albumId: string,
  changes: PartyContributionsPatch,
  signal?: AbortSignal,
): Promise<AlbumPartyStatus> {
  return api<AlbumPartyStatus>(`/api/albums/${albumId}/party-contributions`, {
    method: 'PATCH', json: partyContributionsPatch(changes), signal,
  });
}

export function getAlbumPartySettings(
  albumId: string,
  signal?: AbortSignal,
): Promise<AlbumPartyStatus> {
  return api<AlbumPartyStatus>(`/api/albums/${albumId}/party-settings`, { signal });
}

export function setAlbumPartyMode(
  albumId: string,
  enabled: boolean,
  uploadEnabled?: boolean,
  requireUploadApproval?: boolean,
  signal?: AbortSignal,
  requireMessageApproval?: boolean,
): Promise<AlbumPartyStatus> {
  const json: Record<string, boolean> = { enabled };
  if (uploadEnabled !== undefined) json.uploadEnabled = uploadEnabled;
  if (requireUploadApproval !== undefined) json.requireUploadApproval = requireUploadApproval;
  if (requireMessageApproval !== undefined) json.requireMessageApproval = requireMessageApproval;
  return api<AlbumPartyStatus>(`/api/albums/${albumId}/party-settings`, {
    method: 'PATCH',
    json,
    signal,
  });
}

// --- Owner-side guest CONTENT (normal user auth) ---
//
// Six typed slots, at most one per kind, validated server-side. Every kind comes
// back whether or not the host has written it: an untouched slot arrives at
// version 0 with the product's own default visibility, so the editor renders
// what the server says rather than holding a second opinion about it.

export function listPartyGuestContent(
  partyId: string, signal?: AbortSignal,
): Promise<PartyGuestContentSlot[]> {
  return api<PartyGuestContentSlot[]>(`/api/parties/${partyId}/guest-content`, { signal });
}

// PUT because it states the whole slot. The version is the SLOT's own — editing
// the menu never contends with renaming the party — and 0 creates it.
export function setPartyGuestContent(
  partyId: string,
  kind: PartyGuestContentKind,
  body: {
    enabled: boolean;
    visibleBefore: boolean;
    visibleLive: boolean;
    visibleAfter: boolean;
    content: Record<string, unknown>;
    /**
     * The slot's one photograph: any of the owner's own images, in the party's
     * album or not. Choosing one files it nowhere. null clears it.
     */
    mediaFileItemId: string | null;
    /**
     * How to present it. The server refuses `poster` with no photograph, so a
     * caller clearing the image clears this too.
     */
    mediaPresentation: PartyMediaPresentation;
    /**
     * The words' alignment. Omitted or null leaves the stored choice as it is,
     * so saving the rest of the card never resets it.
     */
    textAlign?: PartyTextAlign | null;
    /** "auto" returns to the whole photograph; omitted leaves the frame. */
    mediaOrientation?: PartyMediaOrientation | 'auto';
    /** Where a fixed frame sits. Omitted or null leaves it; "auto" clears it. */
    mediaCrop?: PartyMediaCrop | null;
    /** Where the words sit; omitted leaves it as it is. */
    textPlacement?: PartyTextPlacement;
    version: number;
  },
  signal?: AbortSignal,
): Promise<PartyGuestContentSlot> {
  return api<PartyGuestContentSlot>(
    `/api/parties/${partyId}/guest-content/${kind}`,
    { method: 'PUT', json: body, signal },
  );
}

// --- Owner-side party upload moderation (normal user auth) ---

export function listPartyUploads(
  albumId: string,
  signal?: AbortSignal,
): Promise<PartyUploadList> {
  return api<PartyUploadList>(`/api/albums/${albumId}/party-uploads`, { signal });
}

// Hide a previously-visible guest upload, approve a pending one, or reject a
// pending one — each removes/adds it from the public party + TV surfaces on the
// next poll. 204 No Content; the caller refreshes the list.
export function moderatePartyUpload(
  albumId: string,
  fileItemId: string,
  action: 'hide' | 'approve' | 'reject' | 'restore',
  signal?: AbortSignal,
): Promise<void> {
  return api<void>(
    `/api/albums/${albumId}/party-uploads/${fileItemId}/${action}`,
    { method: 'POST', signal },
  );
}

// --- Owner-side party PRINT settings (normal user auth) ---

/** One product's own switch, its own budget, and its own usage. */
export interface PartyPrintProductSettings {
  enabled: boolean;
  maxPrints: number;
  /** Prints already accepted into the queue. History: never reset. */
  used: number;
  remaining: number;
  /** What ONE guest may take. 0 means no per-guest limit. */
  perGuest: number;
}

export interface PartyPrintSettings {
  enabled: boolean;
  /**
   * Which machine prints, when the reader is allowed to know.
   *
   * Absent on the Party Crew projection: a collaborator may set what guests
   * print and how much of it, while which printer does it identifies the
   * installation's hardware — the host's, and outliving this evening.
   */
  printStationId?: string | null;
  printerDeviceId?: string | null;
  /** Party-safe stand-in for the pair above: printing IS set up. */
  printerConfigured?: boolean;
  // The products are NEVER summed: they cost different things and the host set
  // them separately.
  photo: PartyPrintProductSettings;
  /** Four photographs on one sheet. */
  grid: PartyPrintProductSettings;
  /** The twin strip: two strips of four on one 10x15 sheet. */
  strip: PartyPrintProductSettings;
  footerText: string | null;
  footerMaxLength: number;
  minBudget: number;
  maxBudget: number;
}

/** Every field optional: an omitted one keeps its value rather than clearing it. */
export interface PartyPrintSettingsPatch {
  enabled?: boolean;
  printStationId?: string;
  printerDeviceId?: string;
  photoEnabled?: boolean;
  photoMaxPrints?: number;
  photoPrintsPerGuest?: number;
  stripEnabled?: boolean;
  stripMaxPrints?: number;
  stripPrintsPerGuest?: number;
  gridEnabled?: boolean;
  gridMaxPrints?: number;
  gridPrintsPerGuest?: number;
  footerText?: string;
}

export function getPartyPrintSettings(
  albumId: string, signal?: AbortSignal,
): Promise<PartyPrintSettings> {
  return api<PartyPrintSettings>(`/api/albums/${albumId}/party-print-settings`, { signal });
}

// A separate endpoint from party-settings on purpose: saving a print budget
// must not be able to rotate a token, flip party mode, or change moderation.
export function setPartyPrintSettings(
  albumId: string, patch: PartyPrintSettingsPatch, signal?: AbortSignal,
): Promise<PartyPrintSettings> {
  return api<PartyPrintSettings>(`/api/albums/${albumId}/party-print-settings`, {
    method: 'PATCH', json: patch, signal,
  });
}

// --- The party's QR card ------------------------------------------------------

/**
 * One sheet of the party's QR for its tables: two cards the printer cuts
 * apart, a photograph of the host's over the code. The address the code
 * carries is the server's to put there; the browser names only the photograph,
 * its framing and the language of the line over the code.
 */
export interface PartyQrCardPrintRequest {
  fileItemId: string;
  /** The shared PhotoPlacement in the card's photograph cell. */
  placement: { centerX: number; centerY: number; zoom: number };
  locale: 'it' | 'en' | 'es' | 'de';
}

/** A photograph the card may carry: its id and its display shape, when known. */
export interface PartyQrCardPhoto {
  fileItemId: string;
  width: number | null;
  height: number | null;
}

/** Every photograph the party shows, newest first — the guests' print studio's rule, not a page. */
export function listPartyQrCardPhotos(albumId: string, signal?: AbortSignal): Promise<PartyQrCardPhoto[]> {
  return api<PartyQrCardPhoto[]>(`/api/albums/${albumId}/party-print/qr-card/photos`, { signal });
}

/** Why a QR card is refused: a direct print's reasons, and three of its own. */
export type PartyQrCardPrintError = OwnerPhotoPrintError | 'party_closed' | 'no_printer' | 'origin_unavailable';

export function submitPartyQrCardPrint(
  albumId: string, request: PartyQrCardPrintRequest, idempotencyKey: string, signal?: AbortSignal,
): Promise<OwnerPhotoPrintAccepted> {
  return api(`/api/albums/${albumId}/party-print/qr-card`, {
    method: 'POST', json: request, headers: { 'Idempotency-Key': idempotencyKey }, signal,
  });
}

// --- Public party landing (anonymous, token-scoped) ---

// THE guest context: one authoritative answer for the canonical QR route.
//
// The URL never changes; what it opens does. The same code carries a guest from
// the invitation, through the party, to the memories — so the landing asks once
// what they are looking at rather than combining two reads to guess.
//
// Deliberately not a row of `showX` booleans. `content` holds only the slots
// that belong to this phase, and `capabilities` only what is genuinely
// available: absence IS the answer, which is what keeps a disabled tile from
// ever being rendered.

/** Which of the three surfaces the guest is standing in front of. */
export type PartyGuestPhase = 'before' | 'live' | 'after';

/** How much of that surface is open. */
export type PartyGuestAccessMode = 'full' | 'library-only';

/**
 * How a slot's photograph participates in the surface.
 *
 * `inline` — the picture sits in the slot's composition, above its words.
 * `poster` — the picture IS the document: the Party shows a deterministic
 * navigation row and opens it whole in the shared viewer.
 *
 * It selects a RENDERING and confers no authority: both resolve the same
 * reference through the same rule, served by the same relation-scoped route.
 */
export type PartyMediaPresentation = 'inline' | 'poster';

/**
 * How a slot's words are aligned. Absent or null means the surface's own
 * default: left in a section, centred in the thank-you.
 */
export type PartyTextAlign = 'left' | 'center';

/**
 * How a slot's inline photograph is framed in its section. Absent or null is
 * the whole photograph at its own proportions; a fixed format crops it where
 * the host placed it, with the party print's own crop maths.
 */
export type PartyMediaOrientation = 'portrait' | 'landscape';

/** Where a fixed frame sits: the print editor's zoom (1..4) and centre (0..1). */
export interface PartyMediaCrop {
  zoom: number;
  centerX: number;
  centerY: number;
}

/**
 * Where a slot's words sit beside its inline photograph: below it — the
 * default — or on it, across the lower part of the picture.
 */
export type PartyTextPlacement = 'below' | 'overlay';

/** What every projection of a slot shares. `content` is the shape its `kind` declares. */
interface PartyGuestContentFields {
  kind: PartyGuestContentKind;
  enabled: boolean;
  visibleBefore: boolean;
  visibleLive: boolean;
  visibleAfter: boolean;
  content: Record<string, unknown>;
  version: number;
  /** Absent on a pre-P5 payload, which meant `inline`. */
  mediaPresentation: PartyMediaPresentation;
  /** The host's alignment, or null/absent for the surface's own default. */
  textAlign?: PartyTextAlign | null;
  /** The inline photograph's frame, or null/absent for the whole photograph. */
  mediaOrientation?: PartyMediaOrientation | null;
  mediaCrop?: PartyMediaCrop | null;
  /** "overlay" puts the words on the photograph; absent or null is below it. */
  textPlacement?: 'overlay' | null;
}

/**
 * One slot as the OWNER edits it. `mediaFileItemId` is the photograph's
 * reference as stored; `mediaUrl` is the owner's own preview of it, present only
 * while the file still qualifies — an id with no url means the photograph went
 * to Trash or into the Private Vault.
 */
export interface PartyGuestContentSlot extends PartyGuestContentFields {
  mediaFileItemId: string | null;
  mediaUrl: string | null;
}

/**
 * One slot as a GUEST receives it. The photograph is an address on the guest's
 * own token, present exactly when there is a picture to show — never the
 * owner's file id.
 */
export interface PartyGuestContentView extends PartyGuestContentFields {
  mediaUrl: string | null;
}

/** Where a capability LIVES, or nothing. The hub builds no route of its own. */
export interface PartyGuestCapabilities {
  contributionUrl: string | null;
  gameUrl: string | null;
  printUrl: string | null;
  faceSearch: boolean;
  /**
   * Where a guest writes a greeting FOR THE SLIDESHOW, or null when this party
   * takes none.
   *
   * Its own field rather than something derived from `contributionUrl`,
   * because deriving it is exactly how a party that takes no greetings ends up
   * offering somewhere to write one. Optional for a backend that predates the
   * switch — and a client that finds it absent falls back to the contribution
   * URL, which is what that backend meant.
   */
  slideshowMessageUrl?: string | null;
  /**
   * The guest book's own route, or null when this party keeps none. Present
   * for as long as the book is READABLE, which outlasts the party itself.
   */
  guestbookUrl?: string | null;
  /**
   * "Guarda il Guestbook": present exactly while the party is LIVE and the
   * regia has opened the whole book to the room — the same route as
   * `guestbookUrl`, offered as its own card only then. It arrives on the
   * party's ordinary poll, so the card comes and goes without a reload.
   */
  guestbookViewUrl?: string | null;
}

export interface PartyGuestLibrary {
  available: boolean;
  accessEndsAt: string | null;
}

export interface PartyGuestContext {
  /** The PARTY's name, which is not its album's — they are separate things. */
  title: string;
  phase: PartyGuestPhase;
  accessMode: PartyGuestAccessMode;
  eventStartsAt: string | null;
  /** Named only where an album means something: at the party, and afterwards. */
  albumName: string | null;
  itemCount: number;
  /**
   * The invitation's hero before the party, already resolved by the server:
   * the invitation's own photograph, else the album's chosen cover, else null
   * for a composition.
   */
  coverUrl: string | null;
  content: PartyGuestContentView[];
  capabilities: PartyGuestCapabilities;
  library: PartyGuestLibrary;
}

/** The six things a party has to say, in the order it says them. */
export const PARTY_GUEST_CONTENT_KINDS = [
  'invitation', 'location', 'dress-code', 'menu', 'info', 'thank-you',
] as const;

export type PartyGuestContentKind = (typeof PARTY_GUEST_CONTENT_KINDS)[number];

// --- Party print studio (anonymous, print-token scoped) ---

/**
 * A composition: one photograph, four on one sheet, or two strips of four the
 * printer cuts apart. Independent of the paper, which is the printer's.
 */
export type PartyPrintProduct = 'photo' | 'grid4' | 'twinStrip4';
/**
 * The paper the printer has loaded, as the operator set it: the photo trade
 * names of DNP's 4x6, 5x7 and 6x8 inch media. 20x15 lies as it is named.
 */
export type PartyPrintPaperSize = '10x15' | '13x18' | '20x15';
/** 'overlay' prints the party's name on a single photograph, which stays untouched. */
export type PartyPrintTheme = 'pure' | 'midnight' | 'event' | 'overlay';
/** The words of an 'overlay' print: name, host's line and number. */
export type PartyPrintOverlayText = 'white' | 'black' | 'red';
/** Its NubArca symbol, chosen independently of the words. */
export type PartyPrintOverlayLogo = 'light' | 'dark';
/** Which logo signs the sheet: the NubArca mark, the album's own logo, or none. */
export type PartyPrintLogo = 'nubarca' | 'custom' | 'none';

/** The logos a party offers besides the NubArca mark, which is always one. */
export interface PartyPrintLogos {
  /** A derived preview of the album's own logo, or null when it has none. */
  customUrl: string | null;
  /** Whether the host lets a guest print with no logo at all. */
  noneAllowed: boolean;
}
/** Absent means the sheet follows the photograph, which is the default. */
export type PartyPrintOrientation = 'portrait' | 'landscape';

export interface PartyPrintFormat {
  type: PartyPrintProduct;
  enabled: boolean;
  /** This product's OWN remaining count for the party. The two are never summed. */
  remaining: number;
  /** The most photographs this format takes. */
  requiredPhotos: number;
  /**
   * Every number of photographs it takes — a twin strip four (the same strip
   * twice) or eight (two strips). Absent from a server from before the choice.
   */
  photoCounts?: number[];
  /**
   * What is left of THIS guest's allowance, or null when the host set no
   * per-guest limit. Null is not zero — it means the ceiling does not exist.
   */
  remainingForYou: number | null;
  /**
   * The printer cuts this sheet itself — the twin strip, always — so the
   * printed sheet, and therefore the preview, carries no cut marks.
   */
  cutByPrinter?: boolean;
  /** The paper this product prints on: the printer's loaded paper. */
  paperSize?: PartyPrintPaperSize;
}

/** A choosable photograph: safe derived URLs only, never an original. */
export interface PartyPrintPhoto {
  hasPhotoText?: boolean;
  photoTextVersion?: number;
  id: string;
  thumbnailUrl: string;
  previewUrl: string;
}

export interface PartyPrintManifest {
  partyName: string;
  footerText: string | null;
  /** Only what the loaded paper can make, in the order they are offered. */
  formats: PartyPrintFormat[];
  photos: PartyPrintPhoto[];
  /** The paper in the printer. Absent from a server before papers: 10x15. */
  paperSize?: PartyPrintPaperSize;
  /** Absent from a server before the choice: the NubArca mark only. */
  logos?: PartyPrintLogos | null;
}

/** A crop, normalised to the auto-oriented source so the server reads it the same. */
/**
 * One photograph on the sheet: how it sits in its slot. A `placement` (the
 * shared PhotoPlacement, zoom down to the photograph's contain) is what the
 * studio sends; the four crop numbers are the older form the server still
 * accepts. Never both.
 */
export type PartyPrintSlot = { useOriginal?: boolean; photoTextVersion?: number } & (
  | { itemId: string; placement: PartyPrintPlacement }
  | { itemId: string; cropX: number; cropY: number; cropWidth: number; cropHeight: number });

export interface PartyPrintPlacement {
  centerX: number;
  centerY: number;
  zoom: number;
}

export interface PartyPrintAccepted {
  jobId: string;
  publicSequence: number;
  product: PartyPrintProduct;
  remainingForProduct: number;
  /** Sheets ahead of this one on the printer. Zero means it is next. */
  queueAhead: number;
}

/** The pipeline's states, reduced to what a guest can act on. */
/** 'waiting_paper': queued, but the printer has another paper in than this sheet's. */
export type PartyPrintState =
  | 'preparing' | 'queued' | 'waiting_paper' | 'printing' | 'completed' | 'failed' | 'unknown';

export interface PartyPrintStatus {
  jobId: string;
  state: PartyPrintState;
  publicSequence: number;
  product: PartyPrintProduct;
}

export function getPartyPrintManifest(
  printToken: string, signal?: AbortSignal,
): Promise<PartyPrintManifest> {
  return api<PartyPrintManifest>(
    `/api/party/${encodeURIComponent(printToken)}/print`, { signal });
}

/**
 * Submit a composition.
 *
 * `idempotencyKey` is minted by the caller and REUSED for retries of the same
 * submission: printing has a physical effect, so a double tap or a replayed
 * request must return the first job rather than start a second sheet.
 */
export function submitPartyPrint(
  printToken: string,
  body: {
    caption?: string;
    textLayout?: PhotoTextLayout;
    guestbookEntryId?: string;
    product: PartyPrintProduct;
    theme: PartyPrintTheme;
    slots: PartyPrintSlot[];
    orientation?: PartyPrintOrientation;
    /** Only with theme 'overlay'. */
    overlayText?: PartyPrintOverlayText;
    overlayLogo?: PartyPrintOverlayLogo;
    /** Absent: the NubArca mark. 'custom' and 'none' only where the manifest offers them. */
    logo?: PartyPrintLogo;
    /** The paper the sheet was composed for; refused as paper_changed if the printer's is not. */
    paperSize?: PartyPrintPaperSize;
  },
  idempotencyKey: string,
  signal?: AbortSignal,
): Promise<PartyPrintAccepted> {
  return api<PartyPrintAccepted>(
    `/api/party/${encodeURIComponent(printToken)}/print`,
    { method: 'POST', json: body, headers: { 'Idempotency-Key': idempotencyKey }, signal });
}

export function getPartyPrintStatus(
  printToken: string, jobId: string, signal?: AbortSignal,
): Promise<PartyPrintStatus> {
  return api<PartyPrintStatus>(
    `/api/party/${encodeURIComponent(printToken)}/print/${encodeURIComponent(jobId)}`,
    { signal });
}

export interface PartyItem {
  isOwnUpload?: boolean;
  canEditPhotoText?: boolean;
  id: string;
  mediaType: 'image' | 'video';
  thumbnailUrl: string;
  previewUrl: string;
  // Present for images (metadata-stripped medium download); null for videos:
  // a party hands out no originals.
  downloadUrl: string | null;
  // A video's adaptive HLS ladder, played by the guest; null for images and on
  // an installation without an HLS provider.
  playbackUrl?: string | null;
}

export interface PartyItems {
  albumName: string;
  items: PartyItem[];
}

// ONE fetch for the landing. What the guest is looking at, how much of it is
// open, what the host wants to tell them and which capabilities are real — all
// of it, from the URL that never changes.
export function getPartyGuestContext(
  token: string, signal?: AbortSignal,
): Promise<PartyGuestContext> {
  return api<PartyGuestContext>(`/api/party/${encodeURIComponent(token)}`, { signal });
}

export function getPartyItems(token: string, signal?: AbortSignal): Promise<PartyItems> {
  return api<PartyItems>(`/api/party/${encodeURIComponent(token)}/items`, { signal });
}

export type PartyChallengeKind = 'dare' | 'penalty' | 'guess' | 'custom';

// How the room decides. The set is designed to grow — rating, multiple choice,
// quiz — so this stays a string union whose members the server also knows;
// nothing here is an index into an ordering.
export type PartyChallengeVotingMode = 'none' | 'binary' | 'choice';

/**
 * One answer the room may pick in a `choice` round, and what it costs.
 *
 * `outcome` is the half that makes the mode worth having — "so the guest of
 * honour has to do this" — and is null when the answer speaks for itself.
 */
export interface PartyChallengeOption {
  id: string;
  label: string;
  outcome: string | null;
}

/** An answer as the composer sends it: no id, because the server mints them. */
export interface PartyChallengeOptionWrite {
  label: string;
  outcome: string | null;
}

/** Two is a choice; six is what a television can still be read from across. */
export const PARTY_CHALLENGE_OPTION_LIMITS = {
  min: 2,
  max: 6,
  labelLength: 60,
  outcomeLength: 200,
} as const;

// The activity's rules, as fields rather than as prose inside `body`. Optional
// on the wire so a response from a server that predates them still parses.
export interface PartyChallengeRules {
  /** null = as long as it takes. */
  durationSeconds?: number | null;
  votingMode?: PartyChallengeVotingMode;
  /** null = the localized default question. */
  voteQuestion?: string | null;
  /**
   * The ballot, for `choice` rounds only — null or absent for every other mode.
   *
   * On a WRITE, omitting it means UNCHANGED, so a client that predates choice
   * rounds cannot wipe the answers a host wrote by saving the form it does
   * understand.
   */
  options?: PartyChallengeOption[] | null;
}

export interface PartyChallenge extends PartyChallengeRules {
  id: string;
  title: string;
  body: string;
  kind: PartyChallengeKind;
  mediaFileItemId: string | null;
  mediaUrl: string | null;
  isEnabled: boolean;
  sortOrder: number;
  voteCount: number;
  createdAt: string;
  updatedAt: string;
}
export interface PartyChallengeList { albumId: string; items: PartyChallenge[]; }
/**
 * A write from the composer.
 *
 * `kind` is OPTIONAL and the composer no longer sends one: the product's
 * activities are activities, and a category the room never sees was decoration
 * on a form. The field stays on the wire for the adaptive game it was designed
 * for — omitted, the server gives a new activity `custom` and leaves an
 * existing one's kind exactly as it was.
 */
export interface PartyChallengeWrite extends Omit<PartyChallengeRules, 'options'> {
  title: string; body: string; kind?: PartyChallengeKind;
  mediaFileItemId: string | null; isEnabled: boolean;
  /**
   * The ballot, WITHOUT ids — the server mints those, and a client that sent
   * one would be claiming to know an identity it cannot have.
   *
   * Omitted means UNCHANGED; an empty array means "this activity has no
   * answers", which is what clears a ballot a host has moved away from. The two
   * are deliberately different, so a client that predates choice rounds cannot
   * wipe one by saving the form it does understand.
   */
  options?: PartyChallengeOptionWrite[];
}
export function listPartyChallenges(albumId: string, signal?: AbortSignal): Promise<PartyChallengeList> {
  return api<PartyChallengeList>(`/api/albums/${albumId}/party-challenges`, { signal });
}
export function createPartyChallenge(albumId: string, value: PartyChallengeWrite): Promise<PartyChallenge> {
  return api<PartyChallenge>(`/api/albums/${albumId}/party-challenges`, { method: 'POST', json: value });
}
export function updatePartyChallenge(albumId: string, id: string, value: PartyChallengeWrite): Promise<PartyChallenge> {
  return api<PartyChallenge>(`/api/albums/${albumId}/party-challenges/${id}`, { method: 'PUT', json: value });
}
export function deletePartyChallenge(albumId: string, id: string): Promise<void> {
  return api<void>(`/api/albums/${albumId}/party-challenges/${id}`, { method: 'DELETE' });
}
export function reorderPartyChallenges(albumId: string, challengeIds: string[]): Promise<void> {
  return api<void>(`/api/albums/${albumId}/party-challenges/order`, {
    method: 'PUT', json: { challengeIds },
  });
}

export interface PartyGuestChallenge {
  id: string; title: string; body: string; kind: PartyChallengeKind;
  mediaUrl: string | null; voted: boolean;
}
export interface PartyGuestChallenges {
  albumName: string; votesPerGuest: number; votesUsed: number; votesRemaining: number;
  items: PartyGuestChallenge[];
}
export interface PartyVoteResult { voted: boolean; votesUsed: number; votesRemaining: number; }
export function listPartyGuestChallenges(token: string, signal?: AbortSignal): Promise<PartyGuestChallenges> {
  return api<PartyGuestChallenges>(`/api/party/${encodeURIComponent(token)}/challenges`, { signal });
}
export function setPartyChallengeVote(token: string, id: string, voted: boolean): Promise<PartyVoteResult> {
  return api<PartyVoteResult>(
    `/api/party/${encodeURIComponent(token)}/challenges/${encodeURIComponent(id)}/vote`,
    { method: voted ? 'PUT' : 'DELETE' },
  );
}

// --- Public party UPLOAD (anonymous, upload-token scoped) ---

export interface PartyUploadResult {
  // Total accepted, kept for compatibility with the pre-video contract.
  accepted: number;
  rejected: number;
  // Per-kind breakdown and quota state. Optional so an older server response
  // still parses; the page treats a missing field as "not reported".
  acceptedPhotos?: number;
  acceptedVideos?: number;
  quotaRejectedPhotos?: number;
  quotaRejectedVideos?: number;
  // null = that kind is unlimited (never 0-means-unlimited on the wire).
  remainingPhotos?: number | null;
  remainingVideos?: number | null;
}

// What this guest may still upload on this link. Created or reused server-side;
// the participant identity itself lives in an HttpOnly cookie this code cannot
// read, which is the point — a quota the client could see is a quota the client
// could edit.
export interface PartyUploadSession {
  maxPhotos: number | null;
  maxVideos: number | null;
  usedPhotos: number;
  usedVideos: number;
  remainingPhotos: number | null;
  remainingVideos: number | null;
  // Greetings, reported the same way: null max and null remaining are the
  // host having set no limit, never "none left".
  maxMessages?: number | null;
  usedMessages?: number;
  remainingMessages?: number | null;
  /** Whether the slideshow composer exists at all. Absent means true, which is
   * what every backend before the switch meant. */
  slideshowMessagesEnabled?: boolean;
  /** Whether PHOTOGRAPHS are open. A party may take dedications and no
   * photographs, and then this page is a page about dedications. */
  uploadEnabled?: boolean;
  /** The book's half of the page, and what this guest has left in it. */
  guestbookEnabled?: boolean;
  maxGuestbookEntries?: number | null;
  usedGuestbookEntries?: number;
  remainingGuestbookEntries?: number | null;
  /** Where the party is, so this page has a way home. Absent on a backend
   * that predates it, and then no link is drawn. */
  partyUrl?: string | null;
}

// Idempotent. Safe to call on every page load: it mints a session the first
// time and reuses it afterwards.
export function startPartyUploadSession(
  uploadToken: string,
  signal?: AbortSignal,
): Promise<PartyUploadSession> {
  return api<PartyUploadSession>(
    `/api/party/${encodeURIComponent(uploadToken)}/upload-session`,
    { method: 'POST', signal },
  );
}

// Declared types the party upload endpoint will consider. The SERVER decides
// what a file really is after ingest; this only keeps the picker and the
// obviously-pointless-upload check honest.
export const PARTY_VIDEO_TYPES = ['video/mp4', 'video/webm', 'video/quicktime'] as const;

export type PartyMediaKind = 'photo' | 'video' | 'unsupported';

// Best-effort client classification from the browser-reported type. UX only:
// it decides which counter a file is charged against locally and which files
// are obviously over quota, never whether the upload is allowed.
export function classifyPartyFile(file: File): PartyMediaKind {
  const type = (file.type || '').toLowerCase();
  if (type.startsWith('image/')) return 'photo';
  if ((PARTY_VIDEO_TYPES as readonly string[]).includes(type)) return 'video';
  return 'unsupported';
}

// Uploads one or more image files to a party album using the separate upload
// token. No auth; the multipart body is sent as-is (the browser sets the
// boundary). Safe count DTO back — no ids or storage internals.
export function uploadToParty(
  uploadToken: string,
  files: File[],
  signal?: AbortSignal,
): Promise<PartyUploadResult> {
  const form = new FormData();
  for (const file of files) {
    form.append('file', file, file.name);
  }
  return api<PartyUploadResult>(`/api/party/${encodeURIComponent(uploadToken)}/upload`, {
    method: 'POST',
    formData: form,
    signal,
  });
}

// Same public upload as uploadToParty, but via XMLHttpRequest so the UI can show
// real BYTE progress (fetch cannot report upload progress). `onProgress` gets a
// 0..1 fraction of bytes sent; it reaches 1 while the server is still processing
// (moderation / derivatives), so the caller should show a "processing" state
// after that until this promise resolves. Same-origin + credentials to match the
// fetch client; errors surface as ApiError so callers keep one error type.
export function uploadToPartyWithProgress(
  uploadToken: string,
  files: File[],
  onProgress?: (fraction: number) => void,
  signal?: AbortSignal,
): Promise<PartyUploadResult> {
  const form = new FormData();
  for (const file of files) {
    form.append('file', file, file.name);
  }
  const url = `/api/party/${encodeURIComponent(uploadToken)}/upload`;
  return new Promise<PartyUploadResult>((resolve, reject) => {
    const xhr = new XMLHttpRequest();
    xhr.open('POST', url);
    xhr.withCredentials = true;
    if (xhr.upload && onProgress) {
      xhr.upload.onprogress = (e) => {
        if (e.lengthComputable && e.total > 0) onProgress(Math.min(1, e.loaded / e.total));
      };
    }
    xhr.onload = () => {
      let parsed: unknown = null;
      const text = xhr.responseText;
      if (text && text.length > 0) {
        try { parsed = JSON.parse(text); } catch { parsed = text; }
      }
      if (xhr.status >= 200 && xhr.status < 300) {
        resolve(parsed as PartyUploadResult);
      } else {
        reject(new ApiError(xhr.status, `Request failed: POST ${url} → ${xhr.status}`, parsed));
      }
    };
    xhr.onerror = () => reject(new ApiError(0, `Request failed: POST ${url}`, null));
    xhr.onabort = () => reject(new DOMException('Aborted', 'AbortError'));
    if (signal) {
      if (signal.aborted) { xhr.abort(); return; }
      signal.addEventListener('abort', () => xhr.abort(), { once: true });
    }
    xhr.send(form);
  });
}

// --- Public party FACE SEARCH ("find your face", anonymous, view-token scoped) ---

// Safe machine status the UI maps to localized copy. The selfie is processed in
// memory server-side and never stored; no similarity score / face id / person id
// / vector is ever returned.
export type PartyFaceSearchStatus =
  | 'ready'
  | 'no_face'
  /**
   * Several faces, and no way to tell which one the guest is. The server
   * REFUSES rather than searching for the largest, because the failure mode of
   * guessing is handing somebody a stranger's evening. Nothing was embedded,
   * matched or recorded.
   */
  | 'multiple_faces'
  | 'invalid_image'
  /**
   * The search was asked to run without a usable confirmation of WHICH face
   * the guest meant — no selection token, or one that is malformed, expired,
   * or minted for a different selfie. Not a verdict about the photograph: the
   * guest takes another one.
   */
  | 'invalid_selection'
  /**
   * The confirmed face could not be found again in the selfie that arrived.
   * A detector may legitimately change its mind between the two calls, and the
   * server refuses rather than embedding a DIFFERENT face than the one framed
   * on the phone.
   */
  | 'face_selection_changed'
  | 'unavailable';

/** What a DETECTION answers. Never 'ready': a detection is not a search. */
export type PartyFaceDetectStatus =
  | 'found'
  | 'no_face'
  | 'multiple_faces'
  | 'invalid_image'
  | 'unavailable';

/**
 * Where the detected face is, as FRACTIONS of the analysed image.
 *
 * Fractions because the phone downscales the selfie before uploading — a pixel
 * box would be in the wrong units the moment it was drawn on what the phone
 * holds. And orientation agrees without arranging it: the browser decodes with
 * `imageOrientation: 'from-image'` and the server auto-orients, so "upright"
 * means the same thing at both ends.
 */
export interface PartyFaceBox {
  x: number;
  y: number;
  width: number;
  height: number;
}

export interface PartyFaceSearchResponse {
  status: PartyFaceSearchStatus;
  // Present only for a ready search (so the guest/TV can re-fetch it).
  searchId: string | null;
  resultCount: number;
  // Party-safe media items (same metadata-stripped derived URLs as the grid).
  items: PartyItem[];
  // Only on a completed search, and only enough to frame the selfie the phone
  // already has — no landmarks, no descriptor, no score.
  face?: PartyFaceBox | null;
}

// Upload one selfie and search THIS party album for matching photos. The server
// returns the safe DTO both on success (200) and on the capability-unavailable
// (503) / invalid-image (400) paths, so we normalise the ApiError body back to a
// PartyFaceSearchResponse the UI can render as a localized state.
export async function partyFaceSearch(
  token: string,
  file: File,
  selectionToken: string,
  signal?: AbortSignal,
): Promise<PartyFaceSearchResponse> {
  const form = new FormData();
  form.append('file', file, file.name);
  // In the BODY, beside the selfie it belongs to. Not in the query string: a
  // URL is the one place a value reliably ends up in an access log and in
  // somebody's history.
  form.append('selectionToken', selectionToken);
  try {
    return await api<PartyFaceSearchResponse>(
      `/api/party/${encodeURIComponent(token)}/face-search`,
      { method: 'POST', formData: form, signal },
    );
  } catch (err) {
    if (
      err instanceof ApiError
      && err.body
      && typeof err.body === 'object'
      && 'status' in (err.body as Record<string, unknown>)
    ) {
      return err.body as PartyFaceSearchResponse;
    }
    throw err;
  }
}

/**
 * The answer to "can you see my face, and where is it?" — with no search.
 *
 * No search id, no items, no count: a detection decided nothing about the
 * album, and a shape that could carry matches would eventually be asked to.
 */
export interface PartyFaceDetectResponse {
  status: PartyFaceDetectStatus;
  face?: PartyFaceBox | null;
  /**
   * The opaque proof of WHICH face this detection chose, handed back with the
   * selfie when the search runs — which is what makes the searched face the
   * framed face rather than whatever the detector prefers on its next run.
   *
   * Present only with a found face. It authorises nothing and identifies
   * nobody. Keep it in memory beside the selfie it belongs to and drop it with
   * that selfie: never a URL, never storage, never a log.
   */
  selectionToken?: string | null;
}

/**
 * Detect the face in one selfie, WITHOUT searching for it.
 *
 * It is the step that lets the phone be honest: "we cannot see your face" and
 * "there are several people here" are reached before anything is embedded,
 * matched or recorded, and the box that comes back is the box the search will
 * use — which is what lets the scanner show the guest the crop their results
 * really come from.
 *
 * Normalises the 400/503 bodies back into a response the UI renders as a
 * localized state, exactly as the search does.
 */
export async function partyFaceDetect(
  token: string,
  file: File,
  signal?: AbortSignal,
): Promise<PartyFaceDetectResponse> {
  const form = new FormData();
  form.append('file', file, file.name);
  try {
    return await api<PartyFaceDetectResponse>(
      `/api/party/${encodeURIComponent(token)}/face-search/detect`,
      { method: 'POST', formData: form, signal },
    );
  } catch (err) {
    if (
      err instanceof ApiError
      && err.body
      && typeof err.body === 'object'
      && 'status' in (err.body as Record<string, unknown>)
    ) {
      return err.body as PartyFaceDetectResponse;
    }
    throw err;
  }
}

// Explicitly activate a completed face search as the paired TV's face filter
// ("Show these photos on TV"). Completing a search never touches the TV by
// itself. The server enforces ordering: 409 {error:"no_matches"} for an empty
// search, 409 {error:"stale_search"} when a newer search is already active,
// 404 for an unknown/expired search.
export interface PartyFaceSearchActivation {
  searchId: string;
  // Server-assigned monotonic activation order (opaque counter).
  activationVersion: number;
}

export function activatePartyFaceSearchTv(
  token: string,
  searchId: string,
  signal?: AbortSignal,
): Promise<PartyFaceSearchActivation> {
  return api<PartyFaceSearchActivation>(
    `/api/party/${encodeURIComponent(token)}/face-search/${encodeURIComponent(searchId)}/activate-tv`,
    { method: 'POST', signal },
  );
}

// Cancel/delete a face search (session + stored face crop server-side). If this
// search is the active TV filter, deleting it also deactivates the TV.
// Idempotent (204 even when already gone); row-scoped, so cancelling an older
// search never removes a newer active TV filter.
export function deletePartyFaceSearch(
  token: string,
  searchId: string,
  signal?: AbortSignal,
): Promise<void> {
  return api<void>(
    `/api/party/${encodeURIComponent(token)}/face-search/${encodeURIComponent(searchId)}`,
    { method: 'DELETE', signal },
  );
}

// Re-fetch a stored face search's currently-visible matches (rank order). Throws
// ApiError(404) once the search expires or the party is disabled.
export function getPartyFaceSearch(
  token: string,
  searchId: string,
  signal?: AbortSignal,
): Promise<PartyFaceSearchResponse> {
  return api<PartyFaceSearchResponse>(
    `/api/party/${encodeURIComponent(token)}/face-search/${encodeURIComponent(searchId)}`,
    { signal },
  );
}

// --- Party guest MESSAGES ---
//
// A text-only channel beside the photo/video stream. Nothing here touches the
// media contract: a message is never a PartyItem and never a TV album item.

export function listPartyMessages(
  albumId: string,
  signal?: AbortSignal,
): Promise<PartyMessageList> {
  return api<PartyMessageList>(`/api/albums/${albumId}/party-messages`, { signal });
}

// Owner or delegate. 204 No Content; the caller refreshes the list. Promoting
// a message that is not currently visible is a 400 — the UI only offers Hero on
// live messages, so this is the backstop rather than an expected path.
export function moderatePartyMessage(
  albumId: string,
  messageId: string,
  action: PartyMessageAction,
  signal?: AbortSignal,
): Promise<void> {
  return api<void>(
    `/api/albums/${albumId}/party-messages/${messageId}/${action}`,
    { method: 'POST', signal },
  );
}

// --- The GUEST BOOK ---
//
// A separate resource from the greetings above, on separate routes, with
// separate types. Every public call takes EITHER guest token — the party's view
// token or the contribution page's upload token — because both open the same
// book; every URL the server returns is already scoped to the token used.

export function getPartyGuestbook(
  token: string,
  signal?: AbortSignal,
): Promise<PartyGuestbookPage> {
  return api<PartyGuestbookPage>(
    `/api/party/${encodeURIComponent(token)}/guestbook`, { signal });
}

/** The photographs a memory may be made from: the main album's, never a video. */
export function getPartyGuestbookPhotos(
  token: string,
  signal?: AbortSignal,
): Promise<PartyGuestbookPhotos> {
  return api<PartyGuestbookPhotos>(
    `/api/party/${encodeURIComponent(token)}/guestbook/photos`, { signal });
}

export interface PartyGuestbookSubmission {
  id: string;
  /** 'pending' when the host reads memories first, else 'visible'. */
  status: 'visible' | 'pending';
  createdAt: string;
  /** What this guest has left, or null for no limit. */
  remaining?: number | null;
  /** The memory exactly as it now reads. */
  entry?: PartyGuestbookEntry | null;
}

export function submitPartyGuestbookEntry(
  token: string,
  memory: PartyGuestbookSubmissionRequest,
  signal?: AbortSignal,
): Promise<PartyGuestbookSubmission> {
  return api<PartyGuestbookSubmission>(
    `/api/party/${encodeURIComponent(token)}/guestbook`,
    { method: 'POST', json: memory, signal },
  );
}

/** Owner or delegate. PARTY-scoped, because the book is: it survives a QR
 * rotation, an album change, and the party having no album at all. */
export function listPartyGuestbook(
  partyId: string,
  signal?: AbortSignal,
): Promise<PartyGuestbookManagerList> {
  return api<PartyGuestbookManagerList>(
    `/api/parties/${partyId}/guestbook`, { signal });
}

export function moderatePartyGuestbookEntry(
  partyId: string,
  entryId: string,
  action: PartyMessageAction,
  signal?: AbortSignal,
): Promise<void> {
  return api<void>(
    `/api/parties/${partyId}/guestbook/${entryId}/${action}`,
    { method: 'POST', signal },
  );
}

// --- THE GUEST BOOK, LIVE (owner) ---
//
// The regia's two decisions about the book during the evening. Album-scoped,
// like the game's control: the live party behind an album is what both act on.

/**
 * A refused live command. NOT an error to show and forget: `control` is the
 * state the refusal was measured against, so the regia adopts it and ends the
 * request correct.
 */
export class PartyGuestbookLiveConflict extends Error {
  constructor(
    readonly code: PartyGuestbookLiveRefusalCode,
    readonly control: PartyGuestbookLiveControl | null,
  ) {
    super(code);
    this.name = 'PartyGuestbookLiveConflict';
  }
}

/** A 403 or 409 from a live command, as the refusal it carries. */
export function asPartyGuestbookLiveConflict(error: unknown): unknown {
  if (error instanceof ApiError && (error.status === 409 || error.status === 403)) {
    const body = error.body as Partial<PartyGuestbookLiveRefusalBody> | null;
    return new PartyGuestbookLiveConflict(
      body?.code ?? (error.status === 403 ? 'forbidden' : 'version_conflict'),
      body?.control ?? null);
  }
  return error;
}

export function getPartyGuestbookLive(
  albumId: string,
  signal?: AbortSignal,
): Promise<PartyGuestbookLiveControl> {
  return api<PartyGuestbookLiveControl>(
    `/api/albums/${encodeURIComponent(albumId)}/party-guestbook-live`, { signal });
}

export async function sendPartyGuestbookLiveCommand(
  albumId: string,
  command: PartyGuestbookLiveCommand,
  expectedVersion: number,
  signal?: AbortSignal,
): Promise<PartyGuestbookLiveControl> {
  try {
    return await api<PartyGuestbookLiveControl>(
      `/api/albums/${encodeURIComponent(albumId)}/party-guestbook-live/commands`,
      { method: 'POST', json: { command, expectedVersion }, signal },
    );
  } catch (error) {
    throw asPartyGuestbookLiveConflict(error);
  }
}

// --- WHERE THE PARTY IS ---

/**
 * The facts a share is composed from: the party's name, when it starts, and
 * its venue.
 *
 * Deliberately no URL of any kind — not the guest link, not an invitation
 * token, not an email address. Telling somebody where the party is and
 * inviting them are different acts, and an address forwarded through a chat
 * must not carry a capability with it.
 */
export interface PartyAddressShare {
  title: string;
  eventStartsAt: string | null;
  venueName: string | null;
  address: string | null;
  note: string | null;
}

/**
 * Records that the host shared where their party is, and hands back the facts
 * to say it with.
 *
 * A POST because sharing is an act the trail records — never the address
 * itself, and never who it went to, which the product does not know. It has
 * NOTHING to do with the guest list: a party with no guests, no groups and no
 * RSVPs answers this exactly as one with two hundred does. `409
 * party_address_missing` means the host has not written the venue yet.
 */
export function sharePartyAddress(
  partyId: string,
  signal?: AbortSignal,
): Promise<PartyAddressShare> {
  return api<PartyAddressShare>(
    `/api/parties/${partyId}/address-share`, { method: 'POST', signal });
}

// --- Public guest message submission (anonymous, upload-token scoped) ---

export interface PartyMessageSubmission {
  id: string;
  // 'pending' when the host reads greetings before they go up, else 'visible'.
  status: 'visible' | 'pending';
  createdAt: string;
}

// --- The GUEST CONSOLE (owner, party.access) ---
//
// The host's "Ospiti" reads the guest list in PAGES (the directory) and one
// group on demand (its detail); it never downloads the whole list. So every
// owner write here asks for `Prefer: return=minimal` and receives only what
// changed — the list's header and the group it touched, a delivery and the
// party, an arrival and the counts — and the page updates the card it holds.
// A refusal that describes a state — a stale version, a party already under
// way, a mailer that is not configured — is a 409 whose body says which
// (`error`, and `party` where a send or share would have published it).

const MINIMAL = { Prefer: PREFER_RETURN_MINIMAL } as const;

/** The whole list at once — for a caller that really needs every group. The console does not. */
export function getPartyGuestList(partyId: string, signal?: AbortSignal): Promise<PartyGuestList> {
  return api<PartyGuestList>(partyGuestListPath(partyId), { signal });
}

/**
 * One page of the directory: searched, filtered and ordered by the server.
 *
 * THE ONLY WAY TO READ IT, and a POST although it reads nothing: the search may
 * be a guest's name, address or phone number, and a query string would put it
 * in the address bar, the history, the Referer of the next request and the
 * access log of every proxy on the way. Routing every page through this one
 * function is what keeps a `?q=` from coming back by hand somewhere.
 */
export function queryPartyGuestDirectory(
  partyId: string, query: GuestDirectoryQuery, signal?: AbortSignal,
): Promise<GuestDirectoryPage> {
  return api<GuestDirectoryPage>(
    partyGuestDirectoryQueryPath(partyId), { method: 'POST', json: query, signal });
}

/** One group in detail, with its card and the party's counts. */
export function getPartyInvitationGroup(
  partyId: string, groupId: string, signal?: AbortSignal,
): Promise<PartyInvitationGroupDetail> {
  return api<PartyInvitationGroupDetail>(partyInvitationGroupDetailPath(partyId, groupId), { signal });
}

export function getPartyRsvpQuestions(
  partyId: string, signal?: AbortSignal,
): Promise<{ questions: PartyRsvpQuestion[] }> {
  return api<{ questions: PartyRsvpQuestion[] }>(partyRsvpQuestionsPath(partyId), { signal });
}

export function createPartyInvitationGroup(
  partyId: string, body: PartyInvitationGroupWrite, signal?: AbortSignal,
): Promise<PartyGuestListMinimal> {
  return api<PartyGuestListMinimal>(
    partyInvitationGroupsPath(partyId), { method: 'POST', json: body, headers: MINIMAL, signal });
}

/** PUT states the NAMED guests whole; the group's own +1s are kept. */
export function updatePartyInvitationGroup(
  partyId: string, groupId: string, body: PartyInvitationGroupWrite, signal?: AbortSignal,
): Promise<PartyGuestListMinimal> {
  return api<PartyGuestListMinimal>(
    partyInvitationGroupPath(partyId, groupId), { method: 'PUT', json: body, headers: MINIMAL, signal });
}

/** Removing a group revokes its personal link and erases its answers. */
export function deletePartyInvitationGroup(
  partyId: string, groupId: string, version: number, signal?: AbortSignal,
): Promise<PartyGuestListMinimal> {
  return api<PartyGuestListMinimal>(
    `${partyInvitationGroupPath(partyId, groupId)}?version=${version}`, { method: 'DELETE', headers: MINIMAL, signal });
}

/** Every link sent or shared before stops opening anything; it must be shared again. */
export function rotatePartyInvitationLink(
  partyId: string, groupId: string, version: number, signal?: AbortSignal,
): Promise<PartyGuestListMinimal> {
  return api<PartyGuestListMinimal>(
    partyInvitationGroupActionPath(partyId, groupId, 'rotate-link'),
    { method: 'POST', json: { version }, headers: MINIMAL, signal });
}

export type PartyInvitationSendResult = PartyInvitationSendMinimal<Party>;

/**
 * One click. `clientRequestId` is minted per click and reused for that click's
 * retries: the same id never sends a second email. `partyVersion` is what lets
 * a first send publish a Draft party without overwriting somebody else's edit.
 */
export function sendPartyInvitation(
  partyId: string,
  groupId: string,
  body: { clientRequestId: string; partyVersion?: number },
  signal?: AbortSignal,
): Promise<PartyInvitationSendResult> {
  return api<PartyInvitationSendResult>(
    partyInvitationGroupActionPath(partyId, groupId, 'send'), { method: 'POST', json: body, headers: MINIMAL, signal });
}

/** Only for a group invited on the link it holds now that has not answered. */
export function remindPartyInvitation(
  partyId: string, groupId: string, clientRequestId: string, signal?: AbortSignal,
): Promise<PartyInvitationSendResult> {
  return api<PartyInvitationSendResult>(
    partyInvitationGroupActionPath(partyId, groupId, 'remind'),
    { method: 'POST', json: { clientRequestId }, headers: MINIMAL, signal });
}

/**
 * WhatsApp or Copia link: the group's CURRENT personal link, composed by the
 * server on its public origin, handed to the host to share. One click, one id;
 * a retry of the click hands back the same link and records nothing new. The
 * answer's link and message are for passing on, never for keeping.
 */
export function sharePartyInvitation(
  partyId: string, groupId: string, body: InvitationShareRequest, signal?: AbortSignal,
): Promise<InvitationShareResult<Party>> {
  return api<InvitationShareResult<Party>>(
    partyInvitationSharePath(partyId, groupId), { method: 'POST', json: body, signal });
}

export function createPartyRsvpQuestion(
  partyId: string, body: PartyRsvpQuestionWrite, signal?: AbortSignal,
): Promise<PartyGuestListMinimal> {
  return api<PartyGuestListMinimal>(
    partyRsvpQuestionsPath(partyId), { method: 'POST', json: body, headers: MINIMAL, signal });
}

/** A question that has been answered may only change its activation. */
export function updatePartyRsvpQuestion(
  partyId: string, questionId: string, body: PartyRsvpQuestionWrite, signal?: AbortSignal,
): Promise<PartyGuestListMinimal> {
  return api<PartyGuestListMinimal>(
    partyRsvpQuestionPath(partyId, questionId), { method: 'PUT', json: body, headers: MINIMAL, signal });
}

/** The whole order, every time: exactly this party's questions, once each. */
export function reorderPartyRsvpQuestions(
  partyId: string, questionIds: string[], signal?: AbortSignal,
): Promise<PartyGuestListMinimal> {
  return api<PartyGuestListMinimal>(partyRsvpQuestionOrderPath(partyId), {
    method: 'PUT', json: { questionIds }, headers: MINIMAL, signal,
  });
}

// --- ATTENDANCE (owner, party.access) ---
//
// Who arrived. Every write answers `{ changed, summary, guest | otherGuest }` —
// whether it changed anything, the counts, and the one person as the record
// now reads them. A refusal that describes a state — the party has not
// started, a name changed meanwhile — is a 409 carrying `{ error, summary }`.

/** The whole attendance at once. The console reads arrivals through the directory instead. */
export function getPartyAttendance(partyId: string, signal?: AbortSignal): Promise<PartyAttendance> {
  return api<PartyAttendance>(partyAttendancePath(partyId), { signal });
}

/** "This person arrived." Idempotent: the first moment recorded is kept. */
export function checkInPartyGuest(
  partyId: string, guestId: string, signal?: AbortSignal,
): Promise<PartyAttendanceChange> {
  return api<PartyAttendanceChange>(
    partyAttendanceGuestPath(partyId, guestId), { method: 'PUT', headers: MINIMAL, signal });
}

/** "That arrival was recorded by mistake" — a correction, never a check-out. */
export function undoPartyGuestCheckIn(
  partyId: string, guestId: string, signal?: AbortSignal,
): Promise<PartyAttendanceChange> {
  return api<PartyAttendanceChange>(
    partyAttendanceGuestPath(partyId, guestId), { method: 'DELETE', headers: MINIMAL, signal });
}

/** Somebody not on the guest list. The request id makes a retry of one add name them once. */
export function createPartyAttendanceGuest(
  partyId: string, body: PartyAttendanceOtherGuestCreate, signal?: AbortSignal,
): Promise<PartyAttendanceChange> {
  return api<PartyAttendanceChange>(
    partyAttendanceOtherGuestsPath(partyId), { method: 'POST', json: body, headers: MINIMAL, signal });
}

export function updatePartyAttendanceGuest(
  partyId: string, attendanceGuestId: string, body: PartyAttendanceOtherGuestUpdate, signal?: AbortSignal,
): Promise<PartyAttendanceChange> {
  return api<PartyAttendanceChange>(
    partyAttendanceOtherGuestPath(partyId, attendanceGuestId), { method: 'PUT', json: body, headers: MINIMAL, signal });
}

export function deletePartyAttendanceGuest(
  partyId: string, attendanceGuestId: string, signal?: AbortSignal,
): Promise<PartyAttendanceChange> {
  return api<PartyAttendanceChange>(
    partyAttendanceOtherGuestPath(partyId, attendanceGuestId), { method: 'DELETE', headers: MINIMAL, signal });
}

// --- The PERSONAL INVITATION (anonymous, invitation-token scoped) ---
//
// Not the party's QR token and never built from one. It opens one group's
// invitation and reply, and — while the party is live — its own people's
// "Sono qui". No upload, game, print or greeting.

/** What a personal link opens, with this client's own guest-content slot shape. */
export type PartyInvitationViewModel = PartyInvitationView<PartyGuestContentView>;

export function getPartyInvitation(token: string, signal?: AbortSignal): Promise<PartyInvitationViewModel> {
  return api<PartyInvitationViewModel>(partyInvitationPath(token), { signal });
}

/**
 * The WHOLE reply. A 409 carries `{ error, invitation }`: `version_conflict`
 * when the group's reply changed meanwhile, `rsvp_closed` once the party has
 * started — either way the page shows the invitation as it now is.
 */
export function submitPartyRsvp(
  token: string, reply: PartyRsvpWrite, signal?: AbortSignal,
): Promise<PartyInvitationViewModel> {
  return api<PartyInvitationViewModel>(partyInvitationRsvpPath(token), { method: 'PUT', json: reply, signal });
}

/**
 * "Sono qui" for one of the group's own people, while the party is live. It
 * answers with the invitation as it now is; a 409 carries `{ error, invitation }`
 * (`attendance_not_open`). It mints no participant: entering the party is a
 * separate step through the party's own public page.
 */
export function selfCheckInPartyGuest(
  token: string, guestId: string, signal?: AbortSignal,
): Promise<PartyInvitationViewModel> {
  return api<PartyInvitationViewModel>(partyInvitationAttendanceGuestPath(token, guestId), { method: 'PUT', signal });
}

/**
 * Takes back the group's OWN "Sono qui". An arrival the host recorded is
 * refused with `attendance_recorded_by_host`: only the host corrects it.
 */
export function undoSelfCheckInPartyGuest(
  token: string, guestId: string, signal?: AbortSignal,
): Promise<PartyInvitationViewModel> {
  return api<PartyInvitationViewModel>(partyInvitationAttendanceGuestPath(token, guestId), { method: 'DELETE', signal });
}

// The UPLOAD token, not the view token: writing is contributing, and the same
// switch that closes photo uploads closes this.
export function submitPartyMessage(
  uploadToken: string,
  message: { displayName?: string | null; text: string },
  signal?: AbortSignal,
): Promise<PartyMessageSubmission> {
  return api<PartyMessageSubmission>(
    `/api/party/${encodeURIComponent(uploadToken)}/messages`,
    { method: 'POST', json: message, signal },
  );
}

export interface AlbumPhotoText { text: string | null; layout: PhotoTextLayout | null; version: number }
export function getPhotoText(endpoint: string, signal?: AbortSignal): Promise<AlbumPhotoText> {
  return api<AlbumPhotoText>(endpoint, { signal });
}
export function savePhotoText(endpoint: string, body: { text: string | null; layout: PhotoTextLayout; expectedVersion: number }): Promise<AlbumPhotoText> {
  return api<AlbumPhotoText>(endpoint, { method: 'PUT', json: body });
}
export function getAlbumPhotoTexts(albumId: string, signal?: AbortSignal): Promise<(AlbumPhotoText & { fileItemId: string })[]> {
  return api(`/api/albums/${encodeURIComponent(albumId)}/photo-text`, { signal });
}

// --- Media sent from the invitation BEFORE the party ---
//
// Two public doors with one shape: the party's own link (its view token) and a
// personal invitation. `open` false means the host offers nothing (no budget,
// not the announced phase, or contributions not permitted) — the page then
// shows no upload at all. Everything sent waits for the host's approval.

export interface PartyPreSubmissionStatus {
  open: boolean;
  max: number;
  used: number;
  remaining: number;
}

export interface PartyPreSubmissionResult {
  accepted: number;
  rejected: number;
  quotaRejected: number;
  remaining: number;
}

export type PartySlideshowSource = 'mixed' | 'presubmitted' | 'live';

export interface PartyPreSubmissionSettings {
  maxPerGuest: number;
  slideshowSource: PartySlideshowSource;
  sectionId: string | null;
  approvedCount: number;
  pendingCount: number;
}

export const PARTY_PRESUBMISSION_MAX_PER_GUEST = 50;

/** `kind` picks the door: the party's own link, or a personal invitation. */
export type PartyPreSubmissionDoor = { kind: 'party' | 'invitation'; token: string };

function preSubmissionPath(door: PartyPreSubmissionDoor): string {
  const base = door.kind === 'party' ? '/api/party' : '/api/party-invitations';
  return `${base}/${encodeURIComponent(door.token)}/presubmissions`;
}

export function getPartyPreSubmissionStatus(
  door: PartyPreSubmissionDoor,
  signal?: AbortSignal,
): Promise<PartyPreSubmissionStatus> {
  return api<PartyPreSubmissionStatus>(preSubmissionPath(door), { signal });
}

export function sendPartyPreSubmissions(
  door: PartyPreSubmissionDoor,
  files: File[],
  signal?: AbortSignal,
): Promise<PartyPreSubmissionResult> {
  const form = new FormData();
  for (const file of files) form.append('file', file, file.name);
  return api<PartyPreSubmissionResult>(preSubmissionPath(door), { method: 'POST', formData: form, signal });
}

export function getPartyPreSubmissionSettings(
  albumId: string,
  signal?: AbortSignal,
): Promise<PartyPreSubmissionSettings> {
  return api<PartyPreSubmissionSettings>(`/api/albums/${albumId}/party-presubmission-settings`, { signal });
}

export function setPartyPreSubmissionSettings(
  albumId: string,
  patch: { maxPerGuest?: number; slideshowSource?: PartySlideshowSource },
  signal?: AbortSignal,
): Promise<PartyPreSubmissionSettings> {
  return api<PartyPreSubmissionSettings>(`/api/albums/${albumId}/party-presubmission-settings`, {
    method: 'PATCH',
    json: patch,
    signal,
  });
}
