import { PartyPreSubmissionCard } from '../party/PartyPreSubmissionCard';
import { AlbumPhotoTextEditor } from '../text/AlbumPhotoTextEditor';
import {
  useCallback, useEffect, useMemo, useRef, useState,
  type ReactNode,
} from 'react';
import { Link, useNavigate, useParams, useSearchParams } from 'react-router';
import {
  ApiError,
  deletePartyFaceSearch,
  getPartyGuestContext,
  type PartyGuestContentKind,
  type PartyGuestContext,
  getPartyItems,
  type PartyItem,
} from '@nubarca/api-client';
import { useI18n, type MessageKey } from '../i18n';
import { PartyFaceSearch, type PartyFaceFilter } from '../components/PartyFaceSearch';
import { PartyGuestDock } from '../components/PartyGuestDock';
import {
  PartyGuestContentSections, hasPresentableContent, isOpenablePoster,
} from '../party/PartyGuestContent';
import { PartyGameAffordance } from '../party/PartyGameAffordance';
import { PartyHubTopBar } from '../party/PartyHubTopBar';
import { useHomeScreenTitle } from '../homeScreen/homeScreen';
import { PublicMediaViewer, type PublicMediaItem } from '../publicMedia/PublicMediaViewer';
import { PublicGallery } from '../publicMedia/PublicGallery';
import {
  PartyAfterHome,
  PartyBeforeHome,
  PartyPhaseChangeBanner,
} from '../party/PartyGuestSurfaces';
import { PRODUCT_NAME } from '../brand/brand';
import {
  forgetPartyPicks, partyPicksScope, printTokenOf, recallPartyPicks, rememberFaceFilter, rememberPartyHome,
  rememberPartyPicks,
} from './partyGuestMemo';
import './PartyGuestHub.css';

// PUBLIC, unauthenticated party album landing. Reached by scanning the QR shown
// on a paired TV (or opening the shared link). View-only: it renders party-safe
// DERIVED media (metadata-stripped thumbnails/previews) and offers a download of
// the same safe medium copy for photos. No login, no upload, no owner identity,
// no metadata, no face/person data — the backend guarantees all of that; this
// page simply shows what the token-scoped API returns. When party mode is
// disabled/revoked the API returns 404 and we show a friendly "unavailable".
//
// THE SHELL. One URL, three surfaces — invitation, party, memories — chosen by
// the phase the server reports. The Live experience below is the one that was
// always here and is deliberately untouched; Before and After are their own
// components, and nothing about the gallery, the lightbox or the capability
// deck was rewritten to make room for them.
type State =
  | { kind: 'loading' }
  | { kind: 'ready'; context: PartyGuestContext; items: PartyItem[] }
  | { kind: 'unavailable' }
  | { kind: 'error' };

// Whether this surface HAS album media at all — during the party, and
// afterwards for as long as the memories last. Before it there is nothing to
// show, and asking anyway would be the client pretending not to know that.
function hasAlbumMedia(context: PartyGuestContext): boolean {
  if (context.phase === 'live') return context.accessMode === 'full';
  return context.phase === 'after' && context.library.available;
}

// Live-refresh interval for the public party view so guest uploads appear
// without a manual reload. Same 10-20s band as the TV surfaces; each poll
// re-checks the token server-side (revoked/disabled/expired → 404).
const PARTY_POLL_MS = 15_000;

// Brand names are not translated: the eyebrow is the product name, and the
// stylesheet is what renders it in caps.
const PARTY_EYEBROW = `${PRODUCT_NAME} Party`;

function CameraIcon() {
  return (
    <svg viewBox="0 0 24 24" aria-hidden="true" focusable="false">
      <path d="M3.5 8.75A2.25 2.25 0 0 1 5.75 6.5h1.6l1.1-1.85A1.5 1.5 0 0 1 9.74 4h4.52a1.5 1.5 0 0 1 1.29.73l1.1 1.87h1.6a2.25 2.25 0 0 1 2.25 2.25v8A2.25 2.25 0 0 1 18.25 19H5.75a2.25 2.25 0 0 1-2.25-2.25Z" />
      <circle cx="12" cy="12.5" r="3.4" />
    </svg>
  );
}

function ChevronIcon({ className }: { className?: string }) {
  return (
    <svg className={className} viewBox="0 0 24 24" aria-hidden="true" focusable="false">
      <path d="m9.5 5.5 6.5 6.5-6.5 6.5" />
    </svg>
  );
}

// Deck iconography: one stroke language for the whole surface — same viewBox,
// same weight, no fills, no emoji, no icon library. Decorative: the card's own
// title is what a screen reader announces.
function FaceFrameIcon() {
  return (
    <svg viewBox="0 0 24 24" aria-hidden="true" focusable="false">
      <path d="M4 8.5V6a2 2 0 0 1 2-2h2.5M15.5 4H18a2 2 0 0 1 2 2v2.5M20 15.5V18a2 2 0 0 1-2 2h-2.5M8.5 20H6a2 2 0 0 1-2-2v-2.5" />
      <circle cx="12" cy="10.6" r="2.6" />
      <path d="M8.2 16.4a4.2 4.2 0 0 1 7.6 0" />
    </svg>
  );
}

function TrophyIcon() {
  return (
    <svg viewBox="0 0 24 24" aria-hidden="true" focusable="false">
      <path d="M7.5 4h9v5a4.5 4.5 0 0 1-9 0Z" />
      <path d="M7.5 5.5H5.2a.7.7 0 0 0-.7.8c.2 2 1.4 3.4 3 3.6M16.5 5.5h2.3a.7.7 0 0 1 .7.8c-.2 2-1.4 3.4-3 3.6" />
      <path d="M12 13.5V17M9 20h6M10 17h4" />
    </svg>
  );
}

function PrinterIcon() {
  return (
    <svg viewBox="0 0 24 24" aria-hidden="true" focusable="false">
      <path d="M7 8.5V4.5h10v4" />
      <path d="M7 17.5H5.5A1.5 1.5 0 0 1 4 16v-4.5a2 2 0 0 1 2-2h12a2 2 0 0 1 2 2V16a1.5 1.5 0 0 1-1.5 1.5H17" />
      <rect x="7" y="14" width="10" height="6" rx="1.2" />
      <path d="M16.8 12.2h.01" />
    </svg>
  );
}

function BookIcon() {
  return (
    <svg viewBox="0 0 24 24" aria-hidden="true" focusable="false">
      <path d="M12 6.5C10.3 5 7.8 4.5 4.5 4.5v13c3.3 0 5.8.5 7.5 2 1.7-1.5 4.2-2 7.5-2v-13c-3.3 0-5.8.5-7.5 2Z" />
      <path d="M12 6.5v13" />
    </svg>
  );
}

function PhotoStackIcon() {
  return (
    <svg viewBox="0 0 24 24" aria-hidden="true" focusable="false">
      <rect x="7.5" y="3.5" width="13" height="13" rx="2.5" />
      <path d="m9.5 13.2 3.1-3.1a1.4 1.4 0 0 1 2 0l3.4 3.4" />
      <circle cx="16.3" cy="7.6" r="1.3" />
      <path d="M16.5 20.5H6a2.5 2.5 0 0 1-2.5-2.5V7.5" />
    </svg>
  );
}

/* One capability = one card in the "what would you like to do?" deck.
 *
 * THE RULE, and it is the whole point of this file's shape:
 *
 *     a capability is rendered only when it is IMPLEMENTED and ENABLED
 *     for THIS party — `available` says so, once, next to the definition.
 *
 * So there is no `{gameEnabled && …}` scattered through the JSX, and no
 * placeholder, "coming soon", or disabled card anywhere: a capability the
 * product does not offer, or that this party has switched off, has no entry in
 * the rendered list at all.
 *
 * ADDING ONE LATER. Dedications, song requests and printing are planned. Each
 * becomes one entry here plus the REAL signal that says it is on for this
 * party — a field the backend adds when the feature ships, never a boolean
 * invented in the frontend to hold its place. And each needs the pair of tests
 * that keeps this rule honest:
 *
 *     enabled  → the card is present
 *     disabled → the card is absent
 *
 * This is a list, deliberately: three cards do not need a registry service, a
 * plugin system or a schema.
 */
type CapabilityTarget =
  | { kind: 'anchor'; href: string }   // somewhere on this page
  | { kind: 'route'; to: string }      // a real party route
  | { kind: 'action'; onSelect: () => void };  // opens something in place

/**
 * How loudly a capability speaks, stated per entry rather than derived from its
 * position: 'signature' leads the deck, 'activity' is something to take part in,
 * 'utility' recedes. A future capability declares its own tier — nothing is
 * promoted to signature just for arriving first.
 */
type CapabilityVariant = 'signature' | 'activity' | 'utility';

interface Capability {
  id: string;
  titleKey: MessageKey;
  descriptionKey: MessageKey;
  icon: ReactNode;
  target: CapabilityTarget;
  variant: CapabilityVariant;
  /** Implemented AND on for this party. Nothing else gets rendered. */
  available: boolean;
  badgeKey?: MessageKey;
}

// The capability deck. Every card is a real destination, so every card is a
// real link — an anchor for somewhere on this page, a router Link for a route.
function CapabilityDeck({ capabilities }: { capabilities: Capability[] }) {
  const { t } = useI18n();
  return (
    <nav className="party-guest-hub-deck" aria-labelledby="party-deck-title">
      <h2 className="party-guest-hub-deck-title" id="party-deck-title">
        {t('partyHub.actions')}
      </h2>
      <ul className="party-guest-hub-deck-grid">
        {capabilities.map((cap) => {
          const body = (
            <>
              <span className="party-guest-hub-capability-icon" aria-hidden="true">
                {cap.icon}
              </span>
              <span className="party-guest-hub-capability-text">
                <strong className="party-guest-hub-capability-title">{t(cap.titleKey)}</strong>
                <span className="party-guest-hub-capability-desc">{t(cap.descriptionKey)}</span>
              </span>
              {cap.badgeKey && (
                <span className="party-guest-hub-capability-badge">{t(cap.badgeKey)}</span>
              )}
            </>
          );
          return (
            <li
              key={cap.id}
              className="party-guest-hub-capability"
              data-variant={cap.variant}
              data-testid={`party-capability-${cap.id}`}
            >
              {cap.target.kind === 'route' && (
                <Link className="party-guest-hub-capability-link" to={cap.target.to}>{body}</Link>
              )}
              {cap.target.kind === 'anchor' && (
                <a className="party-guest-hub-capability-link" href={cap.target.href}>{body}</a>
              )}
              {cap.target.kind === 'action' && (
                <button
                  type="button"
                  className="party-guest-hub-capability-link"
                  onClick={cap.target.onSelect}
                >
                  {body}
                </button>
              )}
            </li>
          );
        })}
      </ul>
    </nav>
  );
}

function sameItemIds(a: PartyItem[], b: PartyItem[]): boolean {
  if (a.length !== b.length) return false;
  for (let i = 0; i < a.length; i += 1) {
    if (a[i].id !== b[i].id || a[i].previewUrl !== b[i].previewUrl
      || a[i].isOwnUpload !== b[i].isOwnUpload || a[i].canEditPhotoText !== b[i].canEditPhotoText) return false;
  }
  return true;
}

export function PartyPage() {
  const [editingPhoto, setEditingPhoto] = useState<PartyItem | null>(null);
  const { token } = useParams<{ token: string }>();
  const { t, tn } = useI18n();
  const navigate = useNavigate();
  // THE POSTER LIVES IN THE URL, and that is the whole reason Back works.
  //
  // Opening one pushes `?poster=<kind>`, so the browser's own Back — and
  // Android's hardware Back, which is the same thing — closes the picture and
  // returns to the party instead of leaving it. Nothing about the query is
  // AUTHORITY: it names a kind, and the slot is then resolved against the
  // server-authorized guest context, so an invented value opens nothing.
  const [searchParams, setSearchParams] = useSearchParams();
  const posterParam = searchParams.get('poster');
  const [state, setState] = useState<State>({ kind: 'loading' });
  // The gallery as it was when the viewer opened, and where in it the guest is:
  // moving through it must not shift under them when the album refreshes.
  const [lightbox, setLightbox] = useState<{ items: PartyItem[]; index: number } | null>(null);
  // The party moving under a guest who is reading is an OFFER, not a takeover.
  //
  // `shownPhase` is the surface they are ON, and it only moves when they say so
  // — polling keeps the context itself fresh, notices the difference, and raises
  // a banner. A reload lands on the new surface directly, which is why this is a
  // courtesy rather than the mechanism.
  const [shownPhase, setShownPhase] = useState<'before' | 'live' | 'after' | null>(null);
  const [movedTo, setMovedTo] = useState<'live' | 'after' | null>(null);
  const [showMemories, setShowMemories] = useState(false);
  const scrollToContent = useCallback(() => {
    document.querySelector('[data-testid="party-content"]')
      ?.scrollIntoView({ behavior: 'smooth', block: 'start' });
  }, []);
  // The tile the viewer was opened from, so focus goes back to it on close.
  const viewerOpenerRef = useRef<HTMLElement | null>(null);
  // Phone-only face filter from a completed face search. The full album stays
  // in state (polling continues untouched); only the visible grid is narrowed.
  // The TV is NEVER affected by this — activation is a separate explicit action
  // inside PartyFaceSearch.
  const [faceFilter, setFaceFilter] = useState<PartyFaceFilter | null>(null);
  // The face-search sheet is opened by its capability card and by nothing else.
  const [faceOpen, setFaceOpen] = useState(false);
  // The guest's own picks for printing. Anonymous, so they live as long as
  // this tab's session with the party: ids only, intersected with what the
  // party serves, and forgotten the moment it stops answering.
  // They are scoped to THIS party (its print token, digested), learnt once the
  // context says where the party prints; until then there is nothing to pick.
  // `owner` is the party page token the scope was learnt under. The route can
  // move to another party without remounting this page, so a scope is only
  // ever cleaned up while its own party is the one on screen: a different party
  // that turns out to be unavailable must never empty this one's picks.
  const [pickState, setPickState] = useState<{ owner: string | null; scope: string | null; ids: string[] }>(
    () => ({ owner: token ?? null, scope: null, ids: [] }));
  useEffect(() => {
    const owner = token ?? null;
    setPickState((current) => (current.owner === owner ? current : { owner, scope: null, ids: [] }));
  }, [token]);
  const picks = pickState.ids;
  const setPicks = useCallback((ids: string[]) => {
    setPickState((current) => ({ ...current, ids }));
  }, []);
  useEffect(() => {
    if (pickState.scope) rememberPartyPicks(pickState.scope, pickState.ids);
  }, [pickState]);
  const togglePick = useCallback((id: string) => {
    setPickState((current) => ({
      ...current,
      ids: current.ids.includes(id) ? current.ids.filter((x) => x !== id) : [...current.ids, id],
    }));
  }, []);
  // The print studio opens on its own token and cannot see this state, so the
  // guest's search result is left where that page can pick it up. Forgotten
  // again the moment the filter is cleared.
  useEffect(() => {
    rememberFaceFilter(faceFilter ? faceFilter.itemIds : null);
  }, [faceFilter]);
  // The studio holds a print token and cannot address the album, so the hub
  // leaves its own path behind for the back link there.
  useEffect(() => {
    if (token) rememberPartyHome(`/party/${token}`);
  }, [token]);
  const galleryRef = useRef<HTMLElement>(null);
  const heroRef = useRef<HTMLElement>(null);
  // The dock appears once the cover is behind the guest, and says which of the
  // two places they are in. Both come from IntersectionObserver rather than a
  // scroll listener: the browser reports the crossings it already computes,
  // instead of this page recomputing geometry on every frame of a scroll.
  const [heroOnScreen, setHeroOnScreen] = useState(true);
  const [galleryOnScreen, setGalleryOnScreen] = useState(false);

  useEffect(() => {
    const hero = heroRef.current;
    const gallery = galleryRef.current;
    if (!hero && !gallery) return;
    const observer = new IntersectionObserver((entries) => {
      for (const entry of entries) {
        if (entry.target === hero) setHeroOnScreen(entry.isIntersecting);
        if (entry.target === gallery) setGalleryOnScreen(entry.isIntersecting);
      }
    });
    if (hero) observer.observe(hero);
    if (gallery) observer.observe(gallery);
    return () => observer.disconnect();
  }, [state.kind]);

  const scrollTo = useCallback((el: HTMLElement | null) => {
    if (!el) return;
    const still = typeof window.matchMedia === 'function'
      && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    el.scrollIntoView?.({ block: 'start', behavior: still ? 'auto' : 'smooth' });
  }, []);

  // Discarding a search belongs to the page, which owns the filter: it drops the
  // local filter and the short-lived server-side search (and its stored face
  // crop) together, from the sheet or from the banner over the gallery.
  const cancelFaceSearch = useCallback((searchId: string | null) => {
    if (token && searchId) {
      void deletePartyFaceSearch(token, searchId).catch(() => { /* best effort */ });
    }
    setFaceFilter(null);
  }, [token]);

  const showFaceResults = useCallback(() => {
    scrollTo(galleryRef.current);
  }, [scrollTo]);

  // Which moments the guest has already been shown. Items arrive appended
  // (the server orders by AddedAt), so a new one lands at the BOTTOM of the
  // gallery, where nobody standing at the top would notice it — hence the
  // count. Tracked by id rather than by length: an owner hiding one photo while
  // a guest uploads another leaves the length unchanged, and that is still a new
  // moment.
  const seenIdsRef = useRef<Set<string> | null>(null);
  const [newMoments, setNewMoments] = useState(0);

  const openViewer = useCallback((items: PartyItem[], index: number, trigger: HTMLElement) => {
    viewerOpenerRef.current = trigger;
    setLightbox({ items, index });
  }, []);

  // THE POSTER, RESOLVED AGAINST THE SERVER'S ANSWER — never against the query.
  //
  // `?poster=menu` names a kind and nothing more. What decides whether anything
  // opens is the guest context: the slot has to exist, be on THIS surface (the
  // server only sends the slots that are), be in poster mode, and still carry a
  // servable address. So `?poster=random`, `?poster=menu` for a slot the host
  // turned off, and a poster whose photograph went to Trash all open exactly
  // nothing — the query is a bookmark, not a capability.
  const posterSlot = useMemo(() => {
    if (!posterParam || state.kind !== 'ready') return null;
    const slot = state.context.content.find((s) => s.kind === posterParam);
    return slot && isOpenablePoster(slot) ? slot : null;
  }, [posterParam, state]);

  // Did WE push this history entry? Close then means Back, so the entry is
  // consumed rather than left behind. Someone who opened `?poster=menu`
  // directly has no entry of ours to pop, and going back would take them out of
  // NubArca entirely — so for them Close rewrites the URL in place.
  const posterPushedRef = useRef(false);

  const openPoster = useCallback((kind: PartyGuestContentKind) => {
    posterPushedRef.current = true;
    // A PUSH, deliberately: this is the entry Back consumes.
    setSearchParams((current) => {
      const next = new URLSearchParams(current);
      next.set('poster', kind);
      return next;
    });
  }, [setSearchParams]);

  const clearPosterParam = useCallback(() => {
    setSearchParams((current) => {
      const next = new URLSearchParams(current);
      next.delete('poster');
      return next;
    }, { replace: true });
  }, [setSearchParams]);

  const closePoster = useCallback(() => {
    if (posterPushedRef.current) {
      posterPushedRef.current = false;
      // Identical to the guest pressing Back, which is what makes the two
      // routes out of a poster behave the same way.
      navigate(-1);
      return;
    }
    clearPosterParam();
  }, [clearPosterParam, navigate]);

  // A poster that stops being available while it is open — the party moved on,
  // the host disabled the slot, the photograph went to Trash — closes on the
  // next context refresh instead of showing stale authority. The query goes
  // with it, so a reload does not try to reopen what is gone. Guarded on
  // `ready`, or a poster deep link would be stripped before its context landed.
  useEffect(() => {
    if (state.kind !== 'ready' || !posterParam || posterSlot) return;
    posterPushedRef.current = false;
    clearPosterParam();
  }, [clearPosterParam, posterParam, posterSlot, state.kind]);

  // Which party token the ready context belongs to. On a move to another party
  // the old context is still in state for a render, and its print scope must
  // not be taken for the new party's.
  const [readyFor, setReadyFor] = useState<string | null>(null);

  const load = useCallback((signal?: AbortSignal) => {
    if (!token) {
      setState({ kind: 'unavailable' });
      return;
    }
    setState({ kind: 'loading' });
    // ONE context fetch decides everything, and the gallery is asked for only
    // where there is one. An invitation must not request album media: the
    // server would refuse it, and asking anyway would be the client pretending
    // it does not know what it is looking at.
    getPartyGuestContext(token, signal)
      .then(async (context) => {
        const items = hasAlbumMedia(context)
          ? (await getPartyItems(token, signal)).items
          : [];
        setState({ kind: 'ready', context, items });
        setReadyFor(token);
        setShownPhase(context.phase);
        setMovedTo(null);
      })
      .catch((err: unknown) => {
        if (err instanceof DOMException && err.name === 'AbortError') return;
        if (err instanceof ApiError && err.status === 404) {
          setState({ kind: 'unavailable' });
          return;
        }
        setState({ kind: 'error' });
      });
  }, [token]);

  useEffect(() => {
    const ctrl = new AbortController();
    load(ctrl.signal);
    return () => ctrl.abort();
  }, [load]);

  // The party MOVING under the guest.
  //
  // The same poll that already keeps the page current re-reads the context, so
  // no second mechanism and no WebSocket: when the phase changes it raises a
  // banner rather than replacing what somebody is reading mid-sentence. The
  // banner is the courtesy; a reload lands on the new surface directly.
  useEffect(() => {
    if (state.kind !== 'ready' || !token) return;
    const timer = window.setInterval(() => {
      getPartyGuestContext(token)
        .then((fresh) => {
          setState((cur) => (cur.kind === 'ready' ? { ...cur, context: fresh } : cur));
          setMovedTo(fresh.phase === shownPhase || fresh.phase === 'before'
            ? null
            : fresh.phase);
        })
        .catch((err: unknown) => {
          if (err instanceof ApiError && err.status === 404) setState({ kind: 'unavailable' });
        });
    }, PARTY_POLL_MS);
    return () => window.clearInterval(timer);
  }, [state.kind, shownPhase, token]);

  // Live refresh: once the album is showing, poll items so newly uploaded photos
  // appear on the public landing page automatically. Adopts the server list
  // (stable append order); a revoked/disabled token → 404 → "unavailable"; an
  // open lightbox whose photo vanished is closed. Transient errors keep the
  // current view.
  useEffect(() => {
    // Only where there IS an album: an invitation polls no gallery.
    if (state.kind !== 'ready' || !token || !hasAlbumMedia(state.context)) return;
    const timer = window.setInterval(() => {
      getPartyItems(token)
        .then((fresh) => {
          setState((cur) => (cur.kind === 'ready' && !sameItemIds(cur.items, fresh.items)
            ? { ...cur, items: fresh.items }
            : cur));
          // A photograph the host hid leaves the viewer's sequence; the one on
          // screen vanishing closes the viewer, as before.
          setLightbox((lb) => {
            if (!lb) return lb;
            const alive = new Set(fresh.items.map((it) => it.id));
            const current = lb.items[lb.index];
            if (!alive.has(current.id)) return null;
            const items = lb.items.filter((it) => alive.has(it.id)).map((it) => fresh.items.find((f) => f.id === it.id)!);
            return sameItemIds(items, lb.items)
              ? lb
              : { items, index: items.findIndex((it) => it.id === current.id) };
          });
        })
        .catch((err: unknown) => {
          if (err instanceof ApiError && err.status === 404) setState({ kind: 'unavailable' });
          // transient error: keep showing what we have
        });
    }, PARTY_POLL_MS);
    return () => window.clearInterval(timer);
  }, [state.kind, token]);

  const readyItems = state.kind === 'ready' ? state.items : null;

  // Revoked, disabled or expired: nothing picked under that grant survives it.
  // Only THIS party's picks are forgotten: another party's in the same tab stay.
  useEffect(() => {
    if (state.kind !== 'unavailable') return;
    setPickState((current) => {
      if (current.owner !== (token ?? null) || !current.scope) return current;
      forgetPartyPicks(current.scope);
      return { ...current, ids: [] };
    });
  }, [state.kind, token]);
  const printScopeToken = state.kind === 'ready' && readyFor === token
    ? printTokenOf(state.context.capabilities.printUrl)
    : null;
  useEffect(() => {
    if (!printScopeToken) return;
    const scope = partyPicksScope(printScopeToken);
    const owner = token ?? null;
    setPickState((current) => (current.owner === owner && current.scope === scope
      ? current
      : { owner, scope, ids: recallPartyPicks(scope) }));
  }, [printScopeToken, token]);
  // Only what this party serves right now counts as picked; a pick from
  // another party, or of a photo taken down since, matches nothing.
  const servedPicks = useMemo(() => {
    const served = new Set((readyItems ?? []).map((item) => item.id));
    return picks.filter((id) => served.has(id));
  }, [picks, readyItems]);
  const pickedSet = useMemo(() => new Set(servedPicks), [servedPicks]);
  useEffect(() => {
    if (!readyItems) return;
    // First sight of the album: everything in it is already "seen".
    if (!seenIdsRef.current) {
      seenIdsRef.current = new Set(readyItems.map((i) => i.id));
      return;
    }
    const seen = seenIdsRef.current;
    setNewMoments(readyItems.reduce((n, i) => (seen.has(i.id) ? n : n + 1), 0));
  }, [readyItems]);

  const acknowledgeMoments = useCallback(() => {
    if (readyItems) seenIdsRef.current = new Set(readyItems.map((i) => i.id));
    setNewMoments(0);
  }, [readyItems]);

  // Escape, the scroll lock and the focus trap belong to PublicMediaViewer,
  // which the gallery and a content poster share. What stays here is the one thing
  // only this page knows: which tile the viewer was opened from, so focus goes
  // back to it.
  useEffect(() => {
    if (!lightbox) return;
    return () => {
      const opener = viewerOpenerRef.current;
      viewerOpenerRef.current = null;
      opener?.focus?.();
    };
  }, [lightbox]);

  // The app itself was chosen from the address at bootstrap; its title is the
  // party's, once it has loaded.
  useHomeScreenTitle(state.kind === 'ready' ? state.context.title : null);

  if (state.kind === 'loading') {
    // Shaped like the finished hero — brand bar, title lines, CTA — so the real
    // content lands where the skeleton already reserved room.
    return (
      <main className="party-guest-hub" aria-busy="true">
        <span className="visually-hidden">{t('common.loading')}</span>
        <div className="party-guest-hub-skeleton-hero" data-testid="party-hub-skeleton">
          <div className="party-guest-hub-skeleton-top">
            <div className="party-guest-hub-shape party-guest-hub-shape-logo" />
            <div className="party-guest-hub-shape party-guest-hub-shape-lang" />
          </div>
          <div className="party-guest-hub-skeleton-lines">
            <div className="party-guest-hub-shape party-guest-hub-shape-eyebrow" />
            <div className="party-guest-hub-shape party-guest-hub-shape-title" />
            <div className="party-guest-hub-shape party-guest-hub-shape-meta" />
            <div className="party-guest-hub-shape party-guest-hub-shape-cta" />
          </div>
        </div>
      </main>
    );
  }
  if (state.kind === 'unavailable') {
    return (
      <main className="party-guest-hub">
        <div className="party-guest-hub-state-page">
          <PartyHubTopBar />
          <div className="party-guest-hub-state">
            <h1>{t('party.unavailableTitle')}</h1>
            <p role="alert">{t('party.unavailableBody')}</p>
          </div>
        </div>
      </main>
    );
  }
  if (state.kind === 'error') {
    return (
      <main className="party-guest-hub">
        <div className="party-guest-hub-state-page">
          <PartyHubTopBar />
          <div className="party-guest-hub-state">
            <h1>{t('party.errorTitle')}</h1>
            <p role="alert">{t('party.errorBody')}</p>
            <button className="party-guest-hub-retry" type="button" onClick={() => load()}>
              {t('common.tryAgain')}
            </button>
          </div>
        </div>
      </main>
    );
  }

  const { context, items } = state;

  // THE SURFACE IS A VALUE, AND THE OVERLAYS ARE NOT PART OF IT.
  //
  // Before, Live and After are three different pages; the full-screen viewer is
  // the same thing on all three. Written as three early returns it was mounted
  // only by whichever branch happened to carry it — which is exactly how
  // `Menu ›` on the invitation came to update the URL and then show nothing at
  // all. The surface is chosen here and the overlays are mounted ONCE below, so
  // a fourth surface cannot silently arrive without them.
  const surface = (() => {
  // Before and After are their own surfaces. The Live experience below is
  // unchanged — this is a fork at the top of the render, not a rewrite of what
  // follows it.
  if (shownPhase === 'before') {
    return (
      <main className="party-guest-hub">
        {/* The invitation opens on the party's own cover, with the brand row
            inside it, rather than on a padded page above a card. */}
        <PartyBeforeHome
          context={context} onOpenPoster={openPoster} topBar={<PartyHubTopBar homeScreen />}
          after={token ? <PartyPreSubmissionCard door={{ kind: 'party', token }} /> : undefined}
        />
        {/* Entering RELOADS: the new surface needs what the old one never asked
            for — an invitation fetched no gallery — so it is fetched now rather
            than half-rendered from stale state. */}
        {movedTo && <PartyPhaseChangeBanner phase={movedTo} onEnter={() => load()} />}
        <PartyGuestDock
          visible
          section="home"
          phase="before"
          hasAlbum={false}
          hasInfo={hasPresentableContent(context.content)}
          contributionUrl={null}
          onHome={() => window.scrollTo({ top: 0, behavior: 'smooth' })}
          onAlbum={() => {}}
          onInfo={scrollToContent}
        />
      </main>
    );
  }

  if (shownPhase === 'after' && !showMemories) {
    return (
      <main className="party-guest-hub">
        <div className="party-guest-hub-state-page">
          <PartyHubTopBar homeScreen />
          <PartyAfterHome
            context={context}
            onOpenMemories={() => setShowMemories(true)}
            onOpenPoster={openPoster}
          />
        </div>
        <PartyGuestDock
          visible
          section="home"
          phase="after"
          hasAlbum={context.library.available}
          hasInfo={context.accessMode === 'full' && hasPresentableContent(context.content)}
          contributionUrl={null}
          onHome={() => window.scrollTo({ top: 0, behavior: 'smooth' })}
          onAlbum={() => setShowMemories(true)}
          onInfo={scrollToContent}
        />
      </main>
    );
  }

  const albumName = context.albumName ?? context.title;
  const coverUrl = context.coverUrl;
  const contributionUrl = context.capabilities.contributionUrl;
  const printUrl = context.capabilities.printUrl;
  const gameUrl = context.capabilities.gameUrl;
  // Present only while the party is live AND the regia has opened the book to
  // the room. It rides the context poll, so the card comes and goes without a
  // reload; writing a memory is a separate door and is not affected.
  const guestbookViewUrl = context.capabilities.guestbookViewUrl ?? null;
  // A BACKEND THAT PREDATES THE SWITCH sends no field at all, and for it the
  // old rule is still the right one: a party that accepts contributions
  // accepts greetings. `null` from a backend that HAS the field means the host
  // switched them off, and is respected as such — which is why `undefined` and
  // Rank-ordered filtered view: face-search matches first-to-last, restricted
  // to items still visible in the live album (a match hidden since the search
  // simply drops out on the next poll).
  const visibleItems = faceFilter
    ? faceFilter.itemIds
      .map((id) => items.find((it) => it.id === id))
      .filter((it): it is PartyItem => it !== undefined)
    : items;

  // What this party actually offers right now. "Share a moment" is deliberately
  // absent: it is the hero's primary CTA and must not be duplicated here.
  // What this party actually offers. Each entry states its own availability;
  // the deck renders the ones that pass and never learns why.
  const capabilities: Capability[] = [
    {
      // The most distinctive NubArca capability, so it leads the deck. The
      // party surface publishes no availability flag for face search — it
      // reports an `unavailable` status at search time instead — so the card is
      // offered whenever the party itself is, exactly as before. When a real
      // public signal exists, it belongs here and nowhere else.
      id: 'face',
      titleKey: 'partyHub.face',
      descriptionKey: 'partyHub.faceHelp',
      icon: <FaceFrameIcon />,
      target: { kind: 'action', onSelect: () => setFaceOpen(true) },
      variant: 'signature',
      available: true,
    },
    {
      // The hosted game. Like printing, the server states where it lives and a
      // null url is the whole answer — there is no route built here from a
      // boolean, and no disabled tile.
      id: 'game',
      titleKey: 'partyHub.game',
      descriptionKey: 'partyHub.gameHelp',
      icon: <TrophyIcon />,
      target: { kind: 'route', to: gameUrl ?? '' },
      variant: 'activity',
      badgeKey: 'partyHub.live',
      available: Boolean(gameUrl),
    },
    {
      // "Guarda il Guestbook". Reading, never writing — and only when the
      // server says so, exactly like the game.
      id: 'guestbook',
      titleKey: 'partyHub.guestbookView',
      descriptionKey: 'partyHub.guestbookViewHelp',
      icon: <BookIcon />,
      target: { kind: 'route', to: guestbookViewUrl ?? '' },
      variant: 'activity',
      available: Boolean(guestbookViewUrl),
    },
    {
      // Printing is PHYSICAL, so this card appears only when a sheet would
      // really come out: the server hands back a print URL exclusively while a
      // live station, a 10x15 printer and a remaining budget all hold at once.
      // There is nothing to derive here and nothing to guess — a null url is
      // the whole answer.
      id: 'print',
      titleKey: 'partyHub.print',
      descriptionKey: 'partyHub.printHelp',
      icon: <PrinterIcon />,
      target: { kind: 'route', to: printUrl ?? '' },
      variant: 'activity',
      available: Boolean(printUrl),
    },
    {
      // The album is what a party landing IS: available whenever the page is.
      id: 'album',
      titleKey: 'partyHub.photos',
      descriptionKey: 'partyHub.photosHelp',
      icon: <PhotoStackIcon />,
      target: { kind: 'anchor', href: '#party-photos' },
      variant: 'utility',
      available: true,
    },
  ];
  const visibleCapabilities = capabilities.filter((cap) => cap.available);
  return (
    <main className="party-guest-hub">
      {/* The event cover IS the first viewport: full-bleed, cropped naturally
          and faded into the page, with the album name and the one action a
          guest needs sitting inside it. */}
      <header className="party-guest-hub-hero" ref={heroRef}>
        <div
          className="party-guest-hub-hero-cover"
          data-testid="party-hub-cover"
          data-cover={coverUrl ? 'photo' : 'fallback'}
          style={coverUrl ? { backgroundImage: `url("${coverUrl}")` } : undefined}
          aria-hidden="true"
        />
        <PartyHubTopBar homeScreen />
        <div className="party-guest-hub-headline">
          <p className="party-guest-hub-eyebrow">{PARTY_EYEBROW}</p>
          <h1 className="party-guest-hub-title">{albumName}</h1>
          <p className="party-guest-hub-meta">
            <span>{tn(items.length, 'party.momentCount')}</span>
            <span className="party-guest-hub-meta-sep" aria-hidden="true">·</span>
            <span className="party-guest-hub-live">
              <span className="party-guest-hub-live-dot" aria-hidden="true" />
              {t('partyHub.live')}
            </span>
          </p>
          {/* Only rendered when the backend actually returned a contribution
              URL — an album with guest uploads closed shows no dead action. */}
          {contributionUrl && (
            // A whole new page, as before — but through the router, so inside
            // a party's app it stays under the app's own path.
            <Link
              reloadDocument
              className="party-guest-hub-cta"
              to={contributionUrl}
              data-testid="party-hub-cta"
            >
              <span className="party-guest-hub-cta-icon">
                <CameraIcon />
              </span>
              <span className="party-guest-hub-cta-text">
                <strong>{t('partyHub.shareMoment')}</strong>
                <span>{t('partyHub.shareMomentHelp')}</span>
              </span>
              <ChevronIcon className="party-guest-hub-cta-chevron" />
            </Link>
          )}
        </div>
      </header>

      <div className="party-guest-hub-body">
      {/* THERE IS ONE GAME, and this is the way into it for a guest who is
          already here. The deck card below is where it LIVES; this says what it
          is doing right now, so nobody has to find the QR card on the table
          again when the host starts. It is a link, never a redirect. */}
      {gameUrl && token && <PartyGameAffordance token={token} gameUrl={gameUrl} />}

      <CapabilityDeck capabilities={visibleCapabilities} />

      {/* While a search is applied the album is NOT the whole album, so the page
          says so and offers the way back — otherwise closing the sheet would
          leave a filtered gallery with nothing explaining it. */}
      {faceFilter && (
        <div className="party-guest-hub-filter" data-testid="party-face-filter">
          <p className="party-guest-hub-filter-text">
            <strong>{t('partyFace.filterActive')}</strong>
            <span>{tn(visibleItems.length, 'partyFace.resultsTitle')}</span>
          </p>
          <button
            type="button"
            className="party-guest-hub-filter-clear"
            data-testid="party-face-filter-clear"
            onClick={() => cancelFaceSearch(faceFilter.searchId)}
          >
            {t('partyFace.showAll')}
          </button>
        </div>
      )}

      {/* What the host wants the guests to know DURING the party — where, what
          to wear, what there is to eat. It sits above the photographs and below
          the actions: information, not a capability, and never a dock item. */}
      <PartyGuestContentSections slots={context.content} onOpenPoster={openPoster} />

      <section
        id="party-photos"
        className="party-guest-hub-gallery"
        ref={galleryRef}
        aria-labelledby="party-gallery-title"
      >
        <header className="party-guest-hub-gallery-head">
          <div className="party-guest-hub-gallery-heading">
            <h2 className="party-guest-hub-gallery-title" id="party-gallery-title">
              {t('party.galleryTitle')}
            </h2>
            <p className="party-guest-hub-gallery-help">{t('party.galleryLiveHelp')}</p>
          </div>
          {/* Filtered, this is a match count and says so — never the album's
              total dressed up as one. */}
          <p className="party-guest-hub-gallery-count" data-testid="party-gallery-count">
            {faceFilter
              ? tn(visibleItems.length, 'partyFace.resultsTitle')
              : tn(items.length, 'party.momentCount')}
          </p>
        </header>

        {/* The live region is the WRAPPER, and it is always in the DOM: a status
            role that appears together with its own content is announced
            unreliably. The pill inside it stays an ordinary button — a control
            is not a status — so the arrival is announced exactly once, by the
            region, and the text is not duplicated anywhere. */}
        <div className="party-guest-hub-gallery-live" role="status">
          {newMoments > 0 && !faceFilter && (
            <button
              type="button"
              className="party-guest-hub-gallery-new"
              data-testid="party-new-moments"
              onClick={acknowledgeMoments}
            >
              {tn(newMoments, 'party.newMoments')}
            </button>
          )}
        </div>

      {printUrl && servedPicks.length > 0 && (
        <div className="party-guest-hub-picks" data-testid="party-picks-bar">
          <span data-testid="party-picks-count">{tn(servedPicks.length, 'party.picksCount')}</span>
          <Link to={printUrl} className="party-guest-hub-picks-print" data-testid="party-picks-print">
            {t('party.printPicks')}
          </Link>
          <button type="button" className="party-guest-hub-picks-clear" data-testid="party-picks-clear"
            onClick={() => setPicks([])}>
            {t('party.clearPicks')}
          </button>
        </div>
      )}

      {visibleItems.length === 0 ? (
        <div className="party-guest-hub-empty" data-testid="party-empty">
          <span className="party-guest-hub-empty-icon" aria-hidden="true"><PhotoStackIcon /></span>
          <p className="party-guest-hub-empty-title">
            {faceFilter ? t('partyFace.noMatches') : t('party.empty')}
          </p>
          {/* A nudge, not a second primary action: the hero's CTA is the one
              way to contribute, and it is a thumb away above this. */}
          {!faceFilter && contributionUrl && (
            <p className="party-guest-hub-empty-help">{t('party.emptyBeFirst')}</p>
          )}
        </div>
      ) : (
        <PublicGallery
          testId="party-grid"
          items={visibleItems.map((item) => ({
            id: item.id, thumbnailUrl: item.thumbnailUrl, isVideo: item.mediaType === 'video',
            badge: item.isOwnUpload ? t('photoEdit.ownUpload') : undefined,
          }))}
          onOpen={(index, tile) => openViewer(visibleItems, index, tile)}
          // Picking is for printing, so it is offered only where printing is.
          picking={printUrl ? {
            picked: pickedSet,
            label: (_item, picked) => t(picked ? 'party.unpick' : 'party.pick'),
            onToggle: togglePick,
          } : undefined}
        />
      )}
      </section>
      </div>

      {/* Navigation, not a second deck. Hidden while the cover is still on
          screen, so the first viewport stays the cover — and hidden means NOT
          RENDERED, so nothing is reachable by Tab behind it. */}
      {/* The party ending under a guest who is looking at it: offered, never
          taken. A reload lands on the memories directly. */}
      {movedTo === 'after' && (
        <PartyPhaseChangeBanner
          phase="after"
          onEnter={() => { setShowMemories(false); load(); }}
        />
      )}

      <PartyGuestDock
        visible={!heroOnScreen}
        section={galleryOnScreen ? 'album' : 'home'}
        phase="live"
        hasInfo={hasPresentableContent(context.content)}
        contributionUrl={contributionUrl}
        onHome={() => scrollTo(heroRef.current)}
        onAlbum={() => scrollTo(galleryRef.current)}
        onInfo={scrollToContent}
      />

      {token && (
        <PartyFaceSearch
          token={token}
          open={faceOpen}
          onOpenChange={setFaceOpen}
          onFilterChange={setFaceFilter}
          onCancelSearch={cancelFaceSearch}
          onShowResults={showFaceResults}
        />
      )}

    </main>
  );
  })();

  return (
    <>
      {surface}

      {/* The gallery photograph or video. The medium PREVIEW, whole and
          uncropped — a video is PLAYED from its ladder, with its poster until
          it starts. It keeps the download the server offered, which is the one
          thing a content poster never has. Only the Live/memories surface has a
          gallery, so `lightbox` is simply null on the other two. */}
      {lightbox && !editingPhoto && (() => {
        const item = lightbox.items[lightbox.index];
        // Clamped HERE, not only by which buttons this render showed: several
        // key presses can land before the next render, each one an update on
        // the last, and none of them may walk off either end of the gallery.
        const move = (delta: number) => setLightbox((lb) => (lb
          ? { ...lb, index: Math.max(0, Math.min(lb.items.length - 1, lb.index + delta)) }
          : lb));
        const shown: PublicMediaItem = {
          id: item.id,
          kind: item.mediaType,
          previewUrl: item.previewUrl,
          playbackUrl: item.playbackUrl ?? null,
          downloadUrl: item.downloadUrl,
        };
        const canPick = state.kind === 'ready' && Boolean(state.context.capabilities.printUrl)
          && item.mediaType !== 'video';
        const picked = pickedSet.has(item.id);
        return (
          <PublicMediaViewer
            item={shown}
            actions={item.canEditPhotoText ? <button type="button" className="public-viewer-action"
              onClick={() => setEditingPhoto(item)}>{t('photoEdit.title')}</button> : undefined}
            selection={canPick ? {
              selected: picked,
              label: t(picked ? 'party.unpick' : 'party.pick'),
              position: picked ? t('partyPrint.position', { n: servedPicks.indexOf(item.id) + 1 }) : null,
              onToggle: () => togglePick(item.id),
            } : undefined}
            label={item.mediaType === 'video' ? t('party.videoViewer') : t('party.photoViewer')}
            onClose={() => setLightbox(null)}
            onPrevious={lightbox.index > 0 ? () => move(-1) : undefined}
            onNext={lightbox.index < lightbox.items.length - 1 ? () => move(1) : undefined}
          />
        );
      })()}

      {editingPhoto && token && <AlbumPhotoTextEditor
        endpoint={`/api/party/${encodeURIComponent(token)}/photos/${editingPhoto.id}/text`}
        previewUrl={editingPhoto.previewUrl}
        onClose={() => setEditingPhoto(null)}
        onSaved={() => {
          setEditingPhoto(null);
          void getPartyItems(token).then((fresh) => {
            setState((cur) => cur.kind === 'ready' ? { ...cur, items: fresh.items } : cur);
            setLightbox((cur) => {
              if (!cur) return null;
              const items = cur.items.map((i) => fresh.items.find((f) => f.id === i.id) ?? i);
              return { ...cur, items };
            });
          });
        }} />}

      {/* A content POSTER, in the same viewer and with no download at all: a
          Party reference authorizes looking at a derived, metadata-stripped
          copy, and never bytes. Common to all three surfaces, because the
          invitation's `Invito ›` and the memories' `Ringraziamento ›` are the
          same act as the party's `Menu ›`. */}
      {posterSlot?.mediaUrl && (
        <PublicMediaViewer
          item={{ id: `poster-${posterSlot.mediaUrl}`, kind: 'image', previewUrl: posterSlot.mediaUrl }}
          label={t('party.photoViewer')}
          onClose={closePoster}
        />
      )}
    </>
  );
}
