import { useCallback, useEffect, useRef, useState } from 'react';
import {
  ApiError,
  listSharedAlbumItems,
  type SharedAlbumItem,
  type SharedAlbumItemKind,
} from '@nubarca/api-client';

// The recipient's half of a shared album: pages of items in the album's curated
// order, filtered by media kind.
//
// Kept apart from the owner's useMediaWorkspace on purpose. That hook speaks the
// owner's query vocabulary — library scope, People, similarity anchors, semantic
// search, sort fields — none of which exists for a recipient, and a shared
// variant of it would be a dozen conditionals guarding capabilities that must
// simply not be reachable. What the two DO share is the presentation: the same
// justified wall, the same viewer, the same Play.

export type SharedItemsPhase =
  | { kind: 'loading' }
  | { kind: 'ready' }
  | { kind: 'loadingMore' }
  | { kind: 'error' }
  // The share is gone: revoked, declined, the album deleted, or the owner's
  // account disabled. Indistinguishable by design, and all the same thing to the
  // person looking at the screen.
  | { kind: 'unavailable' };

export interface SharedAlbumItemsState {
  items: SharedAlbumItem[];
  phase: SharedItemsPhase;
  hasMore: boolean;
  // The whole album, whatever kind is on screen.
  total: number;
  photoCount: number;
  videoCount: number;
  refresh(): void;
  loadMore(): void;
}

export function useSharedAlbumItems(
  albumId: string,
  kind: SharedAlbumItemKind,
  onAuthError: () => void,
  // One subalbum's id, 'none', or null for the whole album.
  section: string | null = null,
): SharedAlbumItemsState {
  const [items, setItems] = useState<SharedAlbumItem[]>([]);
  const [phase, setPhase] = useState<SharedItemsPhase>({ kind: 'loading' });
  const [cursor, setCursor] = useState<string | null>(null);
  const [counts, setCounts] = useState({ total: 0, photoCount: 0, videoCount: 0 });
  const abortRef = useRef<AbortController | null>(null);
  // Bumped to force a reload of the same (album, kind).
  const [reloadToken, setReloadToken] = useState(0);
  // Guards against two overlapping "load the next page" requests, which an
  // observer that fires twice would otherwise start.
  const loadingMoreRef = useRef(false);
  // Every (album, kind, section, reload) is one generation. A next page asked
  // for under an older generation belongs to a list that is no longer on
  // screen: it is aborted, and should its answer arrive anyway it is ignored —
  // its items, cursor and phase included — so a subalbum switch mid-scroll
  // can never append the previous subalbum's photos.
  const generationRef = useRef(0);
  const moreAbortRef = useRef<AbortController | null>(null);

  useEffect(() => {
    abortRef.current?.abort();
    moreAbortRef.current?.abort();
    moreAbortRef.current = null;
    const generation = ++generationRef.current;
    const ctrl = new AbortController();
    abortRef.current = ctrl;
    setPhase({ kind: 'loading' });
    setItems([]);
    setCursor(null);
    loadingMoreRef.current = false;

    listSharedAlbumItems(albumId, { kind, section }, ctrl.signal)
      .then((page) => {
        if (ctrl.signal.aborted || generation !== generationRef.current) return;
        setItems(page.items);
        setCursor(page.nextCursor);
        setCounts({
          total: page.total, photoCount: page.photoCount, videoCount: page.videoCount,
        });
        setPhase({ kind: 'ready' });
      })
      .catch((err) => {
        if (ctrl.signal.aborted || generation !== generationRef.current) return;
        if ((err as Error).name === 'AbortError') return;
        if (err instanceof ApiError && err.status === 401) { onAuthError(); return; }
        setPhase({ kind: err instanceof ApiError && err.status === 404 ? 'unavailable' : 'error' });
      });

    return () => {
      ctrl.abort();
      moreAbortRef.current?.abort();
    };
  }, [albumId, kind, section, reloadToken, onAuthError]);

  const loadMore = useCallback(() => {
    if (cursor === null || loadingMoreRef.current) return;
    loadingMoreRef.current = true;
    const generation = generationRef.current;
    const ctrl = new AbortController();
    moreAbortRef.current = ctrl;
    const stale = () => ctrl.signal.aborted || generation !== generationRef.current;
    setPhase({ kind: 'loadingMore' });
    listSharedAlbumItems(albumId, { kind, cursor, section }, ctrl.signal)
      .then((page) => {
        if (stale()) return;
        // Append by identity, never by trusting the page boundary: a keyset
        // cursor should not repeat, and if it ever does the wall must not show
        // the same tile twice.
        setItems((prev) => {
          const seen = new Set(prev.map((i) => i.fileItemId));
          return [...prev, ...page.items.filter((i) => !seen.has(i.fileItemId))];
        });
        setCursor(page.nextCursor);
        setCounts({
          total: page.total, photoCount: page.photoCount, videoCount: page.videoCount,
        });
        setPhase({ kind: 'ready' });
      })
      .catch((err) => {
        if (stale() || (err as Error).name === 'AbortError') return;
        if (err instanceof ApiError && err.status === 401) { onAuthError(); return; }
        // A membership that ended mid-scroll: the album is simply gone now.
        setPhase({ kind: err instanceof ApiError && err.status === 404 ? 'unavailable' : 'error' });
      })
      .finally(() => {
        // The new generation already reset this flag; a late answer must not
        // clear it from under a page the new list has started.
        if (generation !== generationRef.current) return;
        loadingMoreRef.current = false;
        if (moreAbortRef.current === ctrl) moreAbortRef.current = null;
      });
  }, [albumId, kind, cursor, section, onAuthError]);

  const refresh = useCallback(() => setReloadToken((n) => n + 1), []);

  return {
    items,
    phase,
    hasMore: cursor !== null,
    ...counts,
    refresh,
    loadMore,
  };
}
