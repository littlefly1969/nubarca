import { useCallback, useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { useLocation, useNavigate } from 'react-router';
import {
  ApiError,
  bulkRemoveAlbumItems,
  removeMediaListItems,
  restoreToMediaLibrary,
  type FileMetadata,
  type ImageSortDirection,
  type ImageSortField,
} from '@nubarca/api-client';
import { useAuth } from '../../auth/useAuth';
import { useI18n } from '../../i18n';
import { scrollViewportToTop, useAppScrollViewport } from '../../components/appScroll';
import { MediaViewer, OWNER_FILE_SOURCES, type MediaViewerItem } from '../../components/MediaViewer';
import { useSequencePlayback } from '../playback/useSequencePlayback';
import { MediaMetadataPanel } from '../metadata/MediaMetadataPanel';
import { useMediaSimilarityActions } from '../viewer/mediaViewerActions';
import { AlbumPickerModal } from '../../gallery/AlbumPickerModal';
import { ListPickerModal } from '../../lists/ListPickerModal';
import { MoveToPersonalDialog } from '../actions/MoveToPersonalDialog';
import { useMoveToPersonal } from '../actions/useMoveToPersonal';
import { MoveToExcludedDialog } from '../actions/MoveToExcludedDialog';
import { useMoveToExcluded } from '../actions/useMoveToExcluded';
import { usePeopleIndex } from '../../gallery/workspace/usePeopleIndex';
import { TrashConfirmation } from '../../gallery/workspace/TrashConfirmation';
import { moveFilesToTrash } from '../../gallery/workspace/bulkTrash';
import { usePermissions } from '../../auth/usePermissions';
import { useAccountSelectionStore } from '../../selection/AccountSelectionProvider';
import { SelectionTray } from '../../selection/SelectionTray';
import { SelectionScope } from '../../selection/SelectionScope';

// A photo-only bulk destination (Beauty Lab, Plates, …). `run` receives the
// selected ids; the shell binds the live selection so the page never has to
// reach inside the workspace.
export interface MediaPhotoDestination {
  // Matches the action id in mediaSelectionActions.ts. The MODEL decides
  // whether this destination may be offered at all (photos only, and the
  // Laboratory permissions the server requires); the page supplies only what
  // happens when it is chosen.
  id: 'plates' | 'lithophanes' | 'cutout';
  // Returns an optional already-localized notice to surface on success.
  run(ids: string[]): Promise<string | void> | string | void;
}
import { MediaFastNavigation, canFastNavigate } from './MediaFastNavigation';
import { mediaNavigationKey } from './mediaNavigation';
import { useMediaWorkspace } from './useMediaWorkspace';
import { printStudioPath } from './printStudioPath';
import { useWallSentinel } from './useWallSentinel';
import { MediaKindTabs } from './MediaKindTabs';
import { MediaCommandBar } from './MediaCommandBar';
import { MediaFilterChips } from './MediaFilterChips';
import { MediaFilterSheet } from './MediaFilterSheet';
import { MediaGrid, type SemanticTileMatches } from './MediaGrid';
import { MediaWorkspaceSelectionBar } from './MediaWorkspaceSelectionBar';
import { PRINT_SELECTION_MAX, getMediaSelectionCapabilities } from './mediaSelectionCapabilities';
import { buildMediaSelectionActions, type MediaSelectionActionId } from './mediaSelectionActions';
import {
  buildFilterChips,
  clearActiveFilters,
  clearChip,
  isSemanticActive,
  queryFingerprint,
  normalizeMediaWorkspaceTransition,
  type FilterChipKind,
  type MediaKindScope,
  type MediaLibraryScope,
  type MediaWorkspaceFilters,
  type MediaWorkspaceIdentity,
  type MediaWorkspaceSource,
} from './mediaWorkspaceQuery';

const PANEL_ID = 'media-workspace-panel';

interface Props {
  source: MediaWorkspaceSource;
  identity: MediaWorkspaceIdentity;
  onIdentityChange(next: MediaWorkspaceIdentity): void;
  searchPlaceholder: string;
  photoDestinations?: MediaPhotoDestination[];
  // Album-context callback so the page can refresh its header counts/cover after
  // a membership change. Ignored for the library source.
  onAlbumMembershipChanged?(): void;
  showPhotoPresentation?: boolean;
  // An album the destination picker should open already pointing at — set when
  // the user arrived here from a shared album's "Add from library". It only
  // preselects: the Library stays the ordinary Library, and every other
  // destination is still offered.
  preselectedAlbumId?: string;
  // Bumped by the page when new media arrived (an upload into this album
  // finished). The wall re-reads its first page, but only once nobody is
  // looking at a photo or holding a selection, which a refresh would drop.
  refreshToken?: number;
  // The album page's last viewer action for the item on screen (its «Set as
  // album cover»). Absent everywhere else, so the library viewer is unchanged.
  renderViewerTrailingActions?(fileItemId: string): ReactNode;
  // The album page's «Move to subalbum» chooser for the current picks, supplied
  // only when the caller may curate the album's subalbums. `done` closes it; a
  // message means photos moved: it is announced, the picks are cleared and the
  // wall re-reads (a moved photo may no longer belong to the open subalbum).
  renderSectionMove?(fileItemIds: string[], done: (message: string | null) => void): ReactNode;
}

export function MediaWorkspace({
  source,
  identity,
  onIdentityChange,
  searchPlaceholder,
  photoDestinations = [],
  onAlbumMembershipChanged,
  showPhotoPresentation = false,
  preselectedAlbumId,
  refreshToken,
  renderViewerTrailingActions,
  renderSectionMove,
}: Props) {
  const { t, tn } = useI18n();
  const { invalidateAuth } = useAuth();
  const perms = usePermissions();
  const location = useLocation();
  const people = usePeopleIndex();
  const viewportRef = useAppScrollViewport();

  const accountSelection = useAccountSelectionStore();
  const ws = useMediaWorkspace({
    source,
    identity,
    onAuthError: invalidateAuth,
    selectionStore: accountSelection,
    translate: {
      loadError: t('mediaWs.loadError'),
      loadMoreError: t('mediaWs.loadError'),
      semanticUnavailable: t('gallery.command.noticeUnavailable'),
      semanticIndexing: t('gallery.command.noticeIndexing'),
    },
  });
  const { selection, viewer } = ws;
  const seenRefreshToken = useRef(refreshToken);
  const refreshNow = ws.refresh;
  useEffect(() => {
    if (refreshToken === seenRefreshToken.current) return;
    // A refresh no longer drops the selection (it lives in its store), so only
    // somebody looking at a photo holds it back.
    if (viewer.index !== null) return;
    seenRefreshToken.current = refreshToken;
    refreshNow();
  }, [refreshToken, viewer.index, refreshNow]);
  const [visibleKey, setVisibleKey] = useState<string | null>(null);
  const [previousFailed, setPreviousFailed] = useState(false);
  const previousWindowEpoch = useRef(0);
  const navigationQueryKey = queryFingerprint(identity);
  const navigationLayoutRef = useRef<HTMLDivElement>(null);
  const fastNavigation = canFastNavigate(identity);
  const visibleItem = useCallback((item: import('@nubarca/api-client').MediaItem) => {
    setVisibleKey(mediaNavigationKey(item, identity.sort));
  }, [identity.sort]);
  useEffect(() => {
    const node = navigationLayoutRef.current;
    const chrome = node?.closest('.ws-page')?.querySelector<HTMLElement>('.ws-sticky-chrome');
    if (!node || !chrome || typeof ResizeObserver === 'undefined') return;
    const measure = () => node.style.setProperty('--media-navigation-chrome-height', `${chrome.getBoundingClientRect().height}px`);
    const observer = new ResizeObserver(measure);
    observer.observe(chrome); measure();
    return () => observer.disconnect();
  }, [fastNavigation, ws.items.length > 0]);

  useEffect(() => {
    previousWindowEpoch.current += 1;
    setPreviousFailed(false);
    return () => { previousWindowEpoch.current += 1; };
  }, [navigationQueryKey, ws.scrollTarget?.revision]);

  const jumpTo = (key: string) => {
    // Invalidate earlier-page feedback as soon as a jump starts, before its
    // aborted promise can settle and before the destination has been rendered.
    previousWindowEpoch.current += 1;
    setPreviousFailed(false);
    return ws.jumpTo(key);
  };


  const [sheetOpen, setSheetOpen] = useState(false);
  const [pickerOpen, setPickerOpen] = useState(false);
  const [listPickerOpen, setListPickerOpen] = useState(false);
  const [trashOpen, setTrashOpen] = useState(false);
  const [trayOpen, setTrayOpen] = useState(false);
  const [sectionMoveIds, setSectionMoveIds] = useState<string[] | null>(null);
  const navigate = useNavigate();
  const [busy, setBusy] = useState(false);
  const [restoreBusy, setRestoreBusy] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);
  const [srMessage, setSrMessage] = useState('');
  const [searchText, setSearchText] = useState(identity.filters.common.metadataQuery);
  const filtersButtonRef = useRef<HTMLButtonElement>(null);

  const announce = useCallback((m: string) => setSrMessage(m), []);

  useEffect(() => { setSearchText(identity.filters.common.metadataQuery); }, [identity.filters.common.metadataQuery]);

  // ---- identity mutations (all flow to the URL via onIdentityChange) --------
  const mutate = useCallback((next: MediaWorkspaceIdentity) =>
    onIdentityChange(normalizeMediaWorkspaceTransition(identity, next)), [identity, onIdentityChange]);
  const changeKind = (mediaKind: MediaKindScope) => mutate({ ...identity, mediaKind });
  const changeScope = (libraryScope: MediaLibraryScope) => mutate({ ...identity, libraryScope });
  const applyFilters = (filters: MediaWorkspaceFilters) => { mutate({ ...identity, filters }); setSheetOpen(false); };
  const removeChip = (kind: FilterChipKind) => mutate({ ...identity, filters: clearChip(identity.filters, kind) });
  const clearAll = () => mutate({ ...identity, filters: clearActiveFilters(identity) });
  const changeSort = (sort: ImageSortField, direction: ImageSortDirection) => mutate({ ...identity, sort, direction });
  // "Find similar in Library" applied WITHOUT leaving: this workspace already
  // is the destination, so it pins the photo tab and sets the anchor on the
  // live identity (clearing any visual query — the two are mutually exclusive)
  // rather than re-entering its own route, which would rewrite the query string
  // without re-seeding the identity and would drop the session-only filters.
  // Whether the action is OFFERED is not decided here — see mediaViewerActions.
  const applyLibraryAnchor = useCallback((imageId: string) => {
    mutate({
      ...identity,
      mediaKind: 'image',
      filters: { ...identity.filters, photo: { ...identity.filters.photo, similarTo: imageId, visualQuery: '', semanticTopK: 0 } },
    });
  }, [mutate, identity]);

  // The shared viewer-action resolver. "Explore similar photos" leaves for the
  // dedicated explorer (ranked by score above a threshold rather than filtering
  // this view); the originating location travels in route state so the explorer
  // can offer an accurate way back.
  const similarityActions = useMediaSimilarityActions({
    onNavigate: viewer.close,
    // Only the LIBRARY workspace is the destination of "Find similar in
    // Library". An album workspace renders the same component but is a
    // different collection, so it must travel to the Library like any other
    // origin — applying the anchor to itself would silently mean "similar
    // within this album".
    applyLibraryAnchor: source.kind === 'library' ? applyLibraryAnchor : undefined,
    exploreState: { from: `${location.pathname}${location.search}` },
  });
  const submitSearch = () => {
    if (searchText === identity.filters.common.metadataQuery) return;
    mutate({ ...identity, filters: { ...identity.filters, common: { ...identity.filters.common, metadataQuery: searchText } } });
  };

  // ---- bulk reconciliation --------------------------------------------------
  const pruneMoved = useCallback((ids: string[], message: string) => {
    ws.removeLoadedIds(ids);
    setNotice(message);
    announce(message);
  }, [ws, announce]);
  const reconcile = useCallback((message: string) => {
    ws.reconcileAfterPartialMutation();
    setNotice(message);
    announce(message);
  }, [ws, announce]);

  const moveToPersonal = useMoveToPersonal({
    onFullSuccess: (ids) => pruneMoved(ids, tn(ids.length, 'moveToPersonal.movedAll')),
    onPartialSuccess: ({ moved, total }) => reconcile(t('moveToPersonal.movedPartial', { moved, total })),
  });
  const moveToExcluded = useMoveToExcluded({
    onFullSuccess: (ids) => pruneMoved(ids, tn(ids.length, 'moveToExcluded.movedAll')),
    onPartialSuccess: ({ moved, total }) => reconcile(t('moveToExcluded.movedPartial', { moved, total })),
  });

  const restoreSelected = useCallback(async () => {
    const ids = [...selection.selected];
    if (ids.length === 0 || restoreBusy) return;
    setRestoreBusy(true);
    setNotice(null);
    try {
      const result = await restoreToMediaLibrary(ids);
      if (result.changed === ids.length) pruneMoved(ids, tn(ids.length, 'moveToExcluded.restoredAll'));
      else reconcile(t('moveToExcluded.restoredPartial', { moved: result.changed, total: ids.length }));
    } catch (err) {
      if (err instanceof ApiError && err.status === 401) { invalidateAuth(); return; }
      setNotice(t('moveToExcluded.restoreError'));
    } finally {
      setRestoreBusy(false);
    }
  }, [selection, restoreBusy, pruneMoved, reconcile, t, tn, invalidateAuth]);

  const removeFromAlbum = useCallback(async () => {
    if (source.kind !== 'album') return;
    const ids = [...selection.selected];
    if (ids.length === 0 || busy) return;
    setBusy(true);
    setNotice(null);
    try {
      const result = await bulkRemoveAlbumItems(source.albumId, ids);
      if (result.succeeded === ids.length) pruneMoved(ids, tn(result.succeeded, 'mediaWs.removedFromAlbum'));
      else reconcile(tn(result.succeeded, 'mediaWs.removedFromAlbum'));
      onAlbumMembershipChanged?.();
    } catch (err) {
      if (err instanceof ApiError && err.status === 401) { invalidateAuth(); return; }
      setNotice(t('mediaWs.removeFromAlbumError'));
    } finally {
      setBusy(false);
    }
  }, [source, selection, busy, pruneMoved, reconcile, tn, t, invalidateAuth, onAlbumMembershipChanged]);

  // Takes the picks out of THIS list only. The files, their albums and every
  // other list they are in stay exactly as they were.
  const removeFromList = useCallback(async () => {
    if (source.kind !== 'list') return;
    const ids = [...selection.selected];
    if (ids.length === 0 || busy) return;
    setBusy(true);
    setNotice(null);
    try {
      const result = await removeMediaListItems(source.listId, ids);
      if (result.succeeded === ids.length) pruneMoved(ids, tn(result.succeeded, 'mediaLists.removed'));
      else reconcile(tn(result.succeeded, 'mediaLists.removed'));
      onAlbumMembershipChanged?.();
    } catch (err) {
      if (err instanceof ApiError && err.status === 401) { invalidateAuth(); return; }
      setNotice(t('mediaLists.removeError'));
    } finally {
      setBusy(false);
    }
  }, [source, selection, busy, pruneMoved, reconcile, tn, t, invalidateAuth, onAlbumMembershipChanged]);

  // Every confirmation that acts on the selection says it is the ACCOUNT's
  // selection and counts what lies outside this view, so an action started
  // over a list never looks as if it stopped at the list.
  const onScreen = useMemo(() => new Set(ws.orderedIds), [ws.orderedIds]);
  const scopeOf = (ids: readonly string[]) => <SelectionScope store={selection.store} ids={ids} onScreen={onScreen} />;

  async function confirmTrash() {
    const ids = [...selection.selected];
    if (ids.length === 0) { setTrashOpen(false); return; }
    setBusy(true);
    const result = await moveFilesToTrash(ids, { onAuthError: invalidateAuth });
    // What moved leaves the wall and the selection; what failed stays picked.
    ws.removeLoadedIds(result.moved);
    const done = tn(result.moved.length, 'gallery.ws.trash.done');
    setNotice(done);
    announce(done);
    setBusy(false);
    setTrashOpen(false);
  }

  const onMetadataChanged = useCallback((fileId: string, metadata: FileMetadata) => {
    ws.patchItem(fileId, { title: metadata.user.title, displayName: metadata.effective.displayName });
  }, [ws]);

  // ---- keyboard: Escape clears selection; Ctrl/Cmd+A selects loaded ---------
  const anyOverlayOpen = viewer.isOpen || sheetOpen || trashOpen || pickerOpen || listPickerOpen || trayOpen
    || sectionMoveIds !== null
    || moveToPersonal.isOpen || moveToExcluded.isOpen;
  useEffect(() => {
    function onKey(e: KeyboardEvent) {
      if (e.key === 'Escape' && !anyOverlayOpen && selection.isSelectionActive) { selection.clear(); return; }
      if ((e.ctrlKey || e.metaKey) && (e.key === 'a' || e.key === 'A')) {
        const tag = (e.target as HTMLElement | null)?.tagName;
        if (tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT') return;
        if (anyOverlayOpen || ws.orderedIds.length === 0) return;
        e.preventDefault();
        // ADDS the loaded items: what was picked on other screens stays picked.
        selection.addAll(ws.orderedIds);
      }
    }
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [anyOverlayOpen, selection, ws.orderedIds]);

  // ---- infinite scroll sentinel --------------------------------------------
  // Previous paging must re-evaluate the intersection after each prepend and
  // scroll compensation. Only bottom paging can reuse its prior visibility.
  const previousLoader = useRef(ws.loadPrevious);
  previousLoader.current = ws.loadPrevious;
  const loadPrevious = () => {
    const epoch = previousWindowEpoch.current;
    void previousLoader.current().then((ok) => {
      if (epoch === previousWindowEpoch.current) setPreviousFailed(!ok);
    });
  };
  const previousSentinel = useWallSentinel({
    ready: !ws.navigationBusy && (ws.phase.kind === 'ready' || ws.phase.kind === 'end'),
    hasMore: ws.previousCursor !== null,
    preloadMargin: '240px 0px',
    reobserveKey: ws.items,
    loadMore: () => {
      if (!previousFailed && !ws.navigationBusy && !ws.loadingMore)
        loadPrevious();
    },
  });
  const loadMoreRef = useRef(ws.loadMore);
  loadMoreRef.current = ws.loadMore;
  const setSentinelNode = useWallSentinel({
    ready: ws.phase.kind === 'ready',
    hasMore: ws.hasMore,
    loadMore: ws.loadMore,
  });

  // ---- album Play -----------------------------------------------------------
  // Driven over `ws.items`, which is the CURRENT result: whatever tab, search
  // and filters are active. Play therefore plays what the user is looking at,
  // and pagination extends the sequence as it goes rather than ending it early.
  const openViewerAt = useCallback((i: number) => viewer.open(i), [viewer]);
  const kindAtIndex = useCallback((i: number) => ws.items[i]?.kind, [ws.items]);
  const play = useSequencePlayback({
    count: ws.items.length,
    index: viewer.index,
    kindAt: kindAtIndex,
    onOpen: openViewerAt,
    onIndexChange: viewer.setIndex,
    hasMore: ws.hasMore,
    onNeedMore: () => loadMoreRef.current(),
  });

  // ---- a new result identity starts at the top ------------------------------
  // Changing WHAT is on screen — tab, scope, search, filters, sort, "solo da
  // organizzare" — must not leave the user hundreds of rows down inside a
  // completely different result set. Changing how an item is PRESENTED — opening
  // and closing the viewer, editing metadata, toggling a selection, a live patch —
  // must not move the scroll at all. Keying this on the query fingerprint, the
  // same value that decides whether the workspace refetches, is what separates the
  // two: nothing else can reach it.
  const fingerprint = queryFingerprint(identity);
  const appliedFingerprintRef = useRef(fingerprint);
  useEffect(() => {
    if (appliedFingerprintRef.current === fingerprint) return;
    appliedFingerprintRef.current = fingerprint;
    scrollViewportToTop(viewportRef);
  }, [fingerprint, viewportRef]);

  // VSEM-03: a video opened from a semantic result starts at its matched
  // timestamp; every other item keeps normal playback (undefined → start).
  const viewerItems = useMemo<MediaViewerItem[]>(
    () => ws.items.map((it) => ({
      id: it.id,
      // The owner's own library: the viewer derives the media URLs from the
      // file id, exactly as it always has.
      sources: OWNER_FILE_SOURCES,
      name: it.name,
      displayName: it.displayName,
      kind: it.kind,
      // The original blob size, already on the loaded item: the viewer's summary
      // needs no request for it.
      sizeBytes: it.sizeBytes,
      // SEARCH-SEM-01: an explicitly requested marker timestamp wins for the
      // item actually being opened; everything else keeps the best match. The
      // controller clears the request on close and on in-viewer navigation, so
      // a later item can never inherit it.
      initialPositionMilliseconds: it.kind === 'video'
        ? (viewer.seekMs != null && viewer.index != null && ws.items[viewer.index]?.id === it.id
            ? viewer.seekMs
            : ws.semanticEvidence.get(it.id)?.bestMatch.representativeMilliseconds ?? null)
        : null,
    })),
    [ws.items, ws.semanticEvidence, viewer.seekMs, viewer.index],
  );

  // Representative timestamps for the grid badge (videos only).
  const semanticTimestamps = useMemo(() => {
    const map = new Map<string, number | null>();
    for (const [id, evidence] of ws.semanticEvidence) {
      map.set(id, evidence.bestMatch.representativeMilliseconds);
    }
    return map;
  }, [ws.semanticEvidence]);

  // SEARCH-SEM-01: the COMPLETE evidence for the marker strip. Same source as
  // the badge above — the backend has always returned the additional matches;
  // only the grid was discarding them.
  const semanticMatches = useMemo(() => {
    const map = new Map<string, SemanticTileMatches>();
    for (const [id, evidence] of ws.semanticEvidence) {
      map.set(id, {
        bestMatch: evidence.bestMatch,
        additionalMatches: evidence.additionalMatches,
      });
    }
    return map;
  }, [ws.semanticEvidence]);

  const selectedItems = ws.selectedItems;
  const viewerSelection = useMemo(() => ({
    isSelected: selection.isSelected, toggle: selection.toggle, count: selection.count,
  }), [selection.isSelected, selection.toggle, selection.count]);
  const capabilities = getMediaSelectionCapabilities({
    items: selectedItems,
    source: source.kind,
    scope: identity.libraryScope,
  });

  // What the dock offers: the capability matrix combined with this user's
  // effective permissions, then narrowed to the photo-only destinations this
  // PAGE actually supplies a runner for.
  // Nothing else in this component decides whether an action is available.
  const actionModel = useMemo(() => {
    const model = buildMediaSelectionActions({ capabilities, permissions: perms.all });
    const supplied = new Set<string>(photoDestinations.map((d) => d.id));
    // «Move to subalbum» moves photos WITHIN this album, so it sits with the
    // other Move destinations, and only where the page supplied its chooser.
    const sectionMove = renderSectionMove && source.kind === 'album' && capabilities.canRemoveFromCurrentAlbum
      ? [{ id: 'album-section' as const, labelKey: 'albumSections.moveAction' as const, icon: 'albums' as const }]
      : [];
    return {
      ...model,
      moveTo: [...sectionMove, ...model.moveTo],
      addTo: model.addTo.filter((a) => a.id === 'album' || a.id === 'list' || supplied.has(a.id)),
    };
  }, [capabilities, perms.all, photoDestinations, renderSectionMove, source.kind]);

  // Bind the live selection to the page-supplied photo-only destinations so the
  // page never reaches inside the workspace's selection.
  const runPhotoDestination = useCallback((id: MediaSelectionActionId) => {
    const destination = photoDestinations.find((d) => d.id === id);
    const ids = [...selection.selected];
    if (!destination || ids.length === 0) return;
    void (async () => {
      const msg = await destination.run(ids);
      if (typeof msg === 'string') {
        setNotice(msg); announce(msg); selection.clear();
        // "Solo da organizzare" shows media with NO album. Filing an item into
        // one makes it no longer belong here, so invalidate through the existing
        // refetch rather than keeping a second client-side notion of album
        // membership. Only when the filter is on: an unfiltered library has no
        // reason to re-page itself.
        if (identity.filters.common.albumMembership === 'unassigned') ws.refresh();
      }
    })();
  }, [photoDestinations, selection, announce, identity.filters.common.albumMembership, ws]);

  // ONE dispatcher for the dock. Each branch keeps the flow it already had —
  // the vault dialog, the excluded dialog, the trash confirmation, the album
  // picker — so no action's semantics move with its presentation.
  const runSelectionAction = useCallback((id: MediaSelectionActionId) => {
    // The model is the authority on what may run, not the markup: an id that is
    // not in it was never offered, so it is not executed either.
    const offered = [...actionModel.contextual, ...actionModel.moveTo, ...actionModel.addTo];
    if (!offered.some((a) => a.id === id)) return;
    switch (id) {
      case 'restore': void restoreSelected(); break;
      case 'remove-from-album': void removeFromAlbum(); break;
      case 'remove-from-list': void removeFromList(); break;
      case 'list': setListPickerOpen(true); break;
      case 'personal': moveToPersonal.open([...selection.selected]); break;
      case 'excluded': moveToExcluded.open([...selection.selected]); break;
      case 'trash': setTrashOpen(true); break;
      case 'album': setPickerOpen(true); break;
      case 'album-section': setSectionMoveIds([...selection.selected]); break;
      case 'print': {
        // The print studio, composing its sheets from the selected photographs.
        const path = printStudioPath([...selection.selected], selectedItems,
          source.kind === 'album' ? source.albumId : null);
        if (path) navigate(path);
        else setNotice(t('ownerPrint.tooMany', { max: PRINT_SELECTION_MAX }));
        break;
      }
      default: runPhotoDestination(id);
    }
  }, [actionModel, restoreSelected, removeFromAlbum, removeFromList, moveToPersonal, moveToExcluded, selection, runPhotoDestination,
    selectedItems, navigate, source, t]);

  const semantic = isSemanticActive(identity);
  // Same source as the chips rendered below the command bar, so the badge on
  // the filter trigger and the visible chips can never disagree.
  const activeFilterCount = buildFilterChips(identity).length;
  const isEmpty = ws.items.length === 0;
  const hasActiveText = identity.filters.common.metadataQuery.length > 0
    || identity.filters.photo.visualQuery.trim().length > 0;

  function emptyLabel(): string {
    if (hasActiveText) return t('mediaWs.noResults');
    if (identity.libraryScope === 'excluded') return t('mediaWs.emptyExcluded');
    if (identity.mediaKind === 'image') return t('mediaWs.emptyPhotos');
    if (identity.mediaKind === 'video') return t('mediaWs.emptyVideos');
    return t('mediaWs.empty');
  }

  return (
    <section className={`ws-page media-workspace${selection.isSelectionActive ? ' has-bulk-bar' : ''}`}
      data-interaction-mode={selection.mode} aria-busy={ws.loading}>
      {/* Everything that describes or changes the current result, as ONE region.
          On desktop it stays put at the top of the application scroll viewport
          while the wall passes underneath, so a user thousands of pixels into a
          gallery can still switch tab, search, filter, sort or drop a chip without
          scrolling back. The media itself is never in here. */}
      <div className="ws-sticky-chrome" data-testid="ws-sticky-chrome">
        <div className="ws-kind-row">
          <MediaKindTabs
            value={identity.mediaKind}
            onChange={changeKind}
            panelId={PANEL_ID}
            counts={ws.total !== null ? { all: ws.total, image: ws.photoCount ?? 0, video: ws.videoCount ?? 0 } : null}
          />
          {showPhotoPresentation && identity.mediaKind === 'image' && !semantic && (
            <button
              type="button"
              className="row-action album-play-button"
              data-testid="album-presentation"
              disabled={ws.items.length === 0}
              onClick={() => play.start(0)}
            >
              {t('mediaWs.presentation')}
            </button>
          )}
        </div>

        <MediaCommandBar
          searchPlaceholder={searchPlaceholder}
          searchText={searchText}
          onSearchText={setSearchText}
          onSubmitSearch={submitSearch}
          activeFilterCount={activeFilterCount}
          onOpenFilters={() => setSheetOpen(true)}
          filtersButtonRef={filtersButtonRef}
          showSort={!semantic}
          sort={identity.sort}
          direction={identity.direction}
          onChangeSort={changeSort}
          scope={identity.libraryScope}
          onChangeScope={changeScope}
          selectionMode={selection.isSelectionActive}
          onEnterSelection={() => selection.enterSelection()}
          onClearSelection={selection.clear}
          // Library only: album detail, shared albums and People grids pass
          // nothing, so the control does not exist there at all.
          unassignedOnly={source.kind === 'library'
            ? identity.filters.common.albumMembership === 'unassigned'
            : undefined}
          onToggleUnassignedOnly={source.kind === 'library'
            ? (next) => onIdentityChange({
                ...identity,
                filters: {
                  ...identity.filters,
                  common: {
                    ...identity.filters.common,
                    albumMembership: next ? 'unassigned' : 'any',
                  },
                },
              })
            : undefined}
        />

        <MediaFilterChips identity={identity} people={people} items={ws.items} onRemove={removeChip} onClearAll={clearAll} />

        {/* Belongs to the chrome: it explains the ACTIVE query, so it has to stay
            with the controls that produced it. */}
        {ws.semanticNotice && (
          <p className="muted" role="status" data-testid="ws-semantic-notice">{ws.semanticNotice}</p>
        )}
      </div>

      <div className="visually-hidden" role="status" aria-live="polite" data-testid="ws-sr-live">{srMessage}</div>

      <div id={PANEL_ID} role="tabpanel" aria-labelledby={`media-kind-tab-${identity.mediaKind}`}>
        {ws.loading && <p className="muted" role="status">{t('mediaWs.loading')}</p>}

        {ws.phase.kind === 'errorInitial' && (
          <div className="folder-error" role="alert">
            {ws.error}
            <button type="button" className="retry-button" onClick={ws.refresh}>{t('common.tryAgain')}</button>
          </div>
        )}

        {!ws.loading && ws.phase.kind !== 'errorInitial' && isEmpty && (
          <p className="muted" data-testid="ws-empty">{emptyLabel()}</p>
        )}

        {!isEmpty && (
          <div ref={navigationLayoutRef} className={fastNavigation ? 'media-navigation-layout' : undefined}>
            <div style={{ minWidth: 0 }}>
              {ws.previousCursor && <div ref={previousSentinel} aria-hidden="true" className="gallery-scroll-sentinel" />}
              {ws.previousCursor && <button type="button" className="row-action media-navigation-previous"
                disabled={ws.navigationBusy} onClick={() => {
                  setPreviousFailed(false);
                  loadPrevious();
                }}>{ws.navigationBusy ? t('mediaNav.loading') : t(previousFailed ? 'mediaNav.previousRetry' : 'mediaNav.previous')}</button>}
              <MediaGrid
                items={ws.items}
                orderedIds={ws.orderedIds}
                selection={selection}
                interactionMode={selection.mode}
                onOpen={(index, atMs) => viewer.open(index, atMs)}
                semanticTimestamps={semanticTimestamps}
                semanticMatches={semanticMatches}
                scrollTarget={ws.scrollTarget}
                onVisibleItem={visibleItem}
              />
            </div>
            {fastNavigation && <MediaFastNavigation identity={identity} revision={ws.navigationRevision}
              currentKey={visibleKey} busy={ws.navigationBusy} selectionActive={selection.isSelectionActive}
              onJump={jumpTo} onAuthError={invalidateAuth} />}
          </div>
        )}

        <div className="gallery-scroll-footer">
          {(ws.phase.kind === 'ready' || ws.phase.kind === 'loadingMore') && ws.hasMore && (
            <div ref={setSentinelNode} className="gallery-scroll-sentinel" aria-hidden="true" />
          )}
          <p className="muted" role="status" aria-live="polite">
            {ws.loadingMore ? t('mediaWs.loadingMore') : ''}
          </p>
          {ws.phase.kind === 'end' && !isEmpty && <p className="muted">{t('mediaWs.reachedEnd')}</p>}
          {ws.phase.kind === 'errorMore' && (
            <div className="folder-error" role="alert">
              {ws.error}
              <button type="button" className="retry-button" onClick={ws.retryMore}>{t('common.tryAgain')}</button>
            </div>
          )}
        </div>
      </div>

      {viewer.index !== null && ws.items[viewer.index] !== undefined && (
        <MediaViewer
          items={viewerItems}
          index={viewer.index}
          onClose={() => { play.stop(); viewer.close(); }}
          onIndexChange={viewer.setIndex}
          onNearEnd={() => loadMoreRef.current()}
          selection={viewerSelection}
          renderTrailingActions={renderViewerTrailingActions
            ? (vi) => renderViewerTrailingActions(vi.id)
            : undefined}
          playback={play.active || play.finished
            ? {
              active: play.active,
              finished: play.finished,
              onVideoEnded: play.onVideoEnded,
              onStop: play.stop,
              onReplay: play.replay,
            }
            : undefined}
          renderDetails={({ item: vi, metadata, metadataError, adoptMetadata }) => {
            const current = ws.items.find((it) => it.id === vi.id);
            if (!current) return null;
            return (
              <MediaMetadataPanel
                fileId={current.id}
                kind={current.kind}
                // The viewer already loaded this document for its summary line,
                // so the drawer opens instantly and issues no second request.
                initialData={metadata}
                loadError={metadataError}
                onMetadataChanged={(id, next) => {
                  // Keep the viewer's copy fresh too, so an edited Date Taken
                  // shows in the summary immediately.
                  adoptMetadata(next);
                  onMetadataChanged(id, next);
                }}
                // Two distinct destinations. Eligibility comes from the shared
                // resolver, so this surface cannot drift from the explorer's.
                {...similarityActions({ id: current.id, kind: current.kind })}
              />
            );
          }}
        />
      )}

      <MediaWorkspaceSelectionBar
        active={selection.isSelectionActive}
        count={selection.count}
        busy={busy}
        actions={actionModel}
        restoreBusy={restoreBusy}
        onAction={runSelectionAction}
        onClear={() => { setTrayOpen(false); selection.clear(); }}
        loadedCount={ws.orderedIds.length}
        onSelectLoaded={() => selection.addAll(ws.orderedIds)}
        onOpenTray={() => setTrayOpen(true)}
      />

      {trayOpen && selection.isSelectionActive && (
        <SelectionTray store={selection.store} onClose={() => setTrayOpen(false)} />
      )}

      {notice && <div className="gallery-notice" role="status" data-testid="ws-notice">{notice}</div>}

      <MediaFilterSheet
        open={sheetOpen}
        mediaKind={identity.mediaKind}
        applied={identity.filters}
        people={people.people}
        // Visual search has no album scope on the unified endpoint, so it is
        // offered only where the workspace can actually route it.
        showVisualQuery={source.kind === 'library' || (source.kind === 'album' && identity.mediaKind === 'image')}
        onApply={applyFilters}
        onClose={() => setSheetOpen(false)}
        returnFocusRef={filtersButtonRef}
      />

      {trashOpen && (
        <TrashConfirmation
          count={selection.count}
          scope={scopeOf([...selection.selected])}
          busy={busy}
          onConfirm={confirmTrash}
          onCancel={() => setTrashOpen(false)}
        />
      )}

      {pickerOpen && (
        <AlbumPickerModal
          fileItemIds={[...selection.selected]}
          preselectedAlbumId={preselectedAlbumId}
          onClose={() => setPickerOpen(false)}
          onAdded={(result, albumName) => {
            // The selection has been filed: keeping it would invite the same
            // media being added twice. The picker closes on the same beat and
            // the outcome is reported here, where every other bulk result is.
            selection.clear();
            setPickerOpen(false);
            const parts = [t('albumPicker.successAdded', { added: result.succeeded, album: albumName })];
            if (result.skipped > 0) {
              parts.push(t('albumPicker.successSkipped', { skipped: result.skipped }));
            }
            const msg = parts.join(' ');
            setNotice(msg);
            announce(msg);
            // "Solo da organizzare" lists media with no album: what was just
            // filed no longer belongs in the result.
            if (identity.filters.common.albumMembership === 'unassigned') ws.refresh();
          }}
        />
      )}

      {sectionMoveIds !== null && renderSectionMove?.(sectionMoveIds, (msg) => {
        setSectionMoveIds(null);
        if (msg === null) return;
        selection.clear();
        setNotice(msg);
        announce(msg);
        ws.refresh();
      })}

      {listPickerOpen && (
        <ListPickerModal
          fileItemIds={[...selection.selected]}
          excludeListId={source.kind === 'list' ? source.listId : undefined}
          onClose={() => setListPickerOpen(false)}
          onAdded={(msg) => {
            // Filed, as with an album: the picks are done with.
            selection.clear();
            setListPickerOpen(false);
            setNotice(msg);
            announce(msg);
          }}
        />
      )}

      {moveToPersonal.isOpen && (
        <MoveToPersonalDialog fileIds={moveToPersonal.ids} scope={scopeOf(moveToPersonal.ids)} onClose={moveToPersonal.close} execute={moveToPersonal.execute} />
      )}

      {moveToExcluded.isOpen && (
        <MoveToExcludedDialog count={moveToExcluded.ids.length} scope={scopeOf(moveToExcluded.ids)} onClose={moveToExcluded.close} execute={moveToExcluded.execute} />
      )}
    </section>
  );
}
