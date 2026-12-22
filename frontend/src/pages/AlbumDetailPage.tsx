import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { Link, useNavigate, useParams, useSearchParams } from 'react-router';
import {
  ApiError,
  getAlbum,
  getAlbumPartySettings,
  setAlbumSortDirection,
  type AlbumDetail,
  type AlbumPartyStatus,
} from '@nubarca/api-client';
import { useAuth } from '../auth/useAuth';
import { usePermissions } from '../auth/usePermissions';
import { PERMISSIONS } from '../auth/permissions';
import { useI18n } from '../i18n';
import { AlbumSettingsPanel } from '../albums/AlbumSettingsPanel';
import { AlbumSharePanel } from '../albums/AlbumSharePanel';
import { AlbumSharedContentPanel } from '../albums/AlbumSharedContentPanel';
import { AlbumCopyPanel } from '../albums/AlbumCopyPanel';
import { AlbumUploadButton } from '../albums/AlbumUploadButton';
import { AlbumCoverViewerAction, type AlbumCoverState } from '../albums/AlbumCoverViewerAction';
import { AlbumSectionBar, useAlbumSections } from '../albums/AlbumSectionBar';
import { AlbumSectionPickerModal } from '../albums/AlbumSectionPickerModal';
import { MediaWorkspace } from '../media/workspace/MediaWorkspace';
import { WorkspaceMenu } from '../media/workspace/WorkspaceMenu';
import { useLibraryPhotoDestinations } from '../media/workspace/useLibraryPhotoDestinations';
import { Icon } from '../components/icons/Icon';
import {
  filtersToUrlParams,
  identityFromUrlParams,
  type MediaWorkspaceIdentity,
  type MediaWorkspaceSource,
} from '../media/workspace/mediaWorkspaceQuery';

// Slice 5: the album detail is now a MediaWorkspace (source=album) — the same
// Tutti/Foto/Video + In libreria/Esclusi + filters/grid/viewer/selection the
// library uses — with the album's rename/description/TV/Party/delete controls
// relocated into AlbumSettingsPanel. Albums stay mixed (no photo/video split).

type HeaderStatus =
  | { kind: 'loading' }
  | { kind: 'ready'; album: AlbumDetail; party: AlbumPartyStatus | null }
  | { kind: 'error'; message: string };

export function AlbumDetailPage() {
  const { albumId } = useParams<{ albumId: string }>();
  const navigate = useNavigate();
  const { state, invalidateAuth } = useAuth();
  const canParty = usePermissions().has(PERMISSIONS.partyAccess);
  const { t } = useI18n();
  const [searchParams, setSearchParams] = useSearchParams();
  const [status, setStatus] = useState<HeaderStatus>({ kind: 'loading' });
  const [settingsOpen, setSettingsOpen] = useState(false);
  const overflowButtonRef = useRef<HTMLButtonElement>(null);
  // SHARE-ALBUM-01: sharing is its OWN entry point, not a row buried in
  // Settings next to Show-on-TV and Party. Those grant public/device
  // visibility; this grants a named person an authenticated, revocable
  // membership, and conflating the three is how a user shares the wrong way.
  const [shareOpen, setShareOpen] = useState(false);
  const shareButtonRef = useRef<HTMLButtonElement>(null);
  // SHARE-ALBUM-02: the live album's full content — the owner's own items plus
  // collaborator contributions. Offered only once the album actually has
  // members, so an unshared album keeps exactly the surface it had before and
  // there are never two near-identical views of the same album on screen.
  const [contentOpen, setContentOpen] = useState(false);
  // SHARE-COPY-01: "Send a copy" is its OWN entry point, next to but distinct
  // from "Share". Sharing grants revocable access to media that stays yours;
  // sending a copy gives away an independent album you can never take back.
  // Presenting them as two settings of one control is how somebody gives away
  // an album they only meant to show.
  //
  // This page is the OWNER's album view — a collaborator is routed to
  // SharedAlbumDetailPage instead — so the button is owner-only by construction,
  // and the backend answers any other caller with a 404 regardless.
  const [copyOpen, setCopyOpen] = useState(false);
  // Bumped when an upload batch into this album has arrived: the wall re-reads.
  const [uploadedToken, setUploadedToken] = useState(0);
  const abortRef = useRef<AbortController | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [orderBusy, setOrderBusy] = useState(false);
  // The same "Add to → Plates / Lithophanes" as the library: an album is where
  // the owner usually finds the photos worth sending.
  const photoDestinations = useLibraryPhotoDestinations();

  // `identity` is owned in state (source of truth), seeded ONCE from the URL.
  // Only the shareable subset is mirrored back to the URL, so session-only
  // filters (visual/GPS/dates/favorite/rating/collapse — kept out of the URL)
  // survive an Apply instead of being wiped by a URL round-trip.
  const initialParamsRef = useRef(searchParams);
  const [identity, setIdentity] = useState<MediaWorkspaceIdentity>(
    () => identityFromUrlParams({ kind: 'album', albumId: albumId ?? '' }, initialParamsRef.current),
  );

  // The open subalbum (`?section=`) is part of the wall's source, so every
  // request of the wall — page, navigation, window — carries it.
  const section = identity.source.kind === 'album' ? identity.source.section ?? null : null;
  const source = useMemo<MediaWorkspaceSource>(
    () => section
      ? { kind: 'album', albumId: albumId ?? '', section }
      : { kind: 'album', albumId: albumId ?? '' },
    [albumId, section],
  );
  const sections = useAlbumSections(albumId ?? '');
  const reloadSections = sections.reload;
  const onUploadsLanded = useCallback(() => {
    setUploadedToken((n) => n + 1);
    // New photos land in no subalbum: the chip counts change too.
    reloadSections();
  }, [reloadSections]);

  useEffect(() => {
    if (!albumId) return;
    abortRef.current?.abort();
    const ctrl = new AbortController();
    abortRef.current = ctrl;
    setStatus({ kind: 'loading' });
    // Party settings are only ASKED for by a caller who may have them. Without
    // `party.access` the server answers 403 — correctly — and requesting it
    // anyway would turn a permission the user simply does not hold into a
    // failure to load their own album.
    Promise.all([
      getAlbum(albumId, ctrl.signal),
      canParty ? getAlbumPartySettings(albumId, ctrl.signal) : Promise.resolve(null),
    ])
      .then(([album, party]) => {
        setStatus({ kind: 'ready', album, party });
        // The album's date order in the owner's chosen direction is what this
        // wall opens on, unless the address names a sort of its own.
        const fromUrl = initialParamsRef.current;
        if (!fromUrl.has('sort') && !fromUrl.has('direction')) {
          setIdentity((prev) => ({ ...prev, sort: 'datetaken', direction: album.sortDirection }));
        }
      })
      .catch((err) => {
        if ((err as Error).name === 'AbortError') return;
        if (err instanceof ApiError && err.status === 401) { invalidateAuth(); return; }
        if (err instanceof ApiError && err.status === 404) { void navigate('/albums'); return; }
        setStatus({ kind: 'error', message: t('albumDetail.loadError') });
      });
    return () => ctrl.abort();
  }, [albumId, canParty, invalidateAuth, navigate, t]);

  const onIdentityChange = useCallback((next: MediaWorkspaceIdentity) => {
    setIdentity(next);
    setSearchParams(filtersToUrlParams(next), { replace: true });
  }, [setSearchParams]);

  // The owner turns the album around. It is the album's order for everybody —
  // members, the TV, the party wall — so it is saved, not just a view setting,
  // and this wall follows it at once.
  const toggleOrder = useCallback(async (album: AlbumDetail) => {
    if (orderBusy) return;
    const next = album.sortDirection === 'asc' ? 'desc' : 'asc';
    setOrderBusy(true);
    setNotice(null);
    try {
      const updated = await setAlbumSortDirection(album.id, next);
      setStatus((prev) => prev.kind === 'ready' ? { ...prev, album: updated } : prev);
      onIdentityChange({ ...identity, sort: 'datetaken', direction: updated.sortDirection });
      setNotice(updated.sortDirection === 'asc' ? t('albumOrder.nowOldestFirst') : t('albumOrder.nowNewestFirst'));
    } catch (err) {
      if (err instanceof ApiError && err.status === 401) { invalidateAuth(); return; }
      setNotice(t('albumOrder.error'));
    } finally {
      setOrderBusy(false);
    }
  }, [identity, invalidateAuth, onIdentityChange, orderBusy, t]);

  const selectSection = useCallback((next: string | null) => {
    const nextSource: MediaWorkspaceSource = next
      ? { kind: 'album', albumId: albumId ?? '', section: next }
      : { kind: 'album', albumId: albumId ?? '' };
    onIdentityChange({ ...identity, source: nextSource });
  }, [albumId, identity, onIdentityChange]);

  const sectionList = sections.list;
  // «Move to subalbum» is offered only to whoever may curate the subalbums.
  const renderSectionMove = useMemo(() => {
    if (!sectionList?.canEdit || !albumId) return undefined;
    return (fileItemIds: string[], done: (message: string | null) => void) => (
      <AlbumSectionPickerModal
        albumId={albumId}
        sections={sectionList.sections}
        fileItemIds={fileItemIds}
        onClose={() => done(null)}
        onMoved={(message) => { reloadSections(); done(message); }}
      />
    );
  }, [albumId, sectionList, reloadSections]);

  const adoptCover = useCallback((next: AlbumCoverState) => {
    setStatus((prev) => prev.kind === 'ready'
      ? { ...prev, album: { ...prev.album, version: next.version, coverFileItemId: next.coverFileItemId } }
      : prev);
  }, []);

  if (state.status !== 'authed' || !albumId) return null;
  if (status.kind === 'loading') return <div className="page-container"><p>{t('common.loading')}</p></div>;
  if (status.kind === 'error') {
    return (
      <div className="page-container">
        <p className="page-error" role="alert">{status.message}</p>
        <Link to="/albums">{t('albumDetail.backToAlbums')}</Link>
      </div>
    );
  }

  const { album, party } = status;

  return (
    <section className="ws-page-outer" data-testid="album-detail-page">
      <header className="ws-page-header album-detail-header album-owner-context">
        <div className="album-detail-title-row">
          <Link to="/albums" className="album-context-back" aria-label={t('albumDetail.backToAlbums')}>
            <Icon name="chevron-left" />
          </Link>
          <h1 title={album.name}>{album.name}</h1>
          <div className="album-detail-header-actions">
            <AlbumUploadButton
              albumId={album.id}
              albumName={album.name}
              onLanded={onUploadsLanded}
              dropEnabled={!shareOpen && !copyOpen && !contentOpen && !settingsOpen}
            />
            <button
              type="button"
              ref={shareButtonRef}
              className="row-action"
              data-testid="album-open-share"
              onClick={() => setShareOpen(true)}
            >
              {t('albumShare.openButton')}
            </button>
            <WorkspaceMenu label={t('mediaWs.albumActions')} testId="album-more-actions" buttonRef={overflowButtonRef}
              actions={[
                { id: 'content', label: t('albumContent.tab'), icon: 'edit', testId: 'album-open-content', onSelect: () => setContentOpen(true) },
                {
                  id: 'order',
                  label: album.sortDirection === 'asc' ? t('albumOrder.showNewestFirst') : t('albumOrder.showOldestFirst'),
                  icon: 'sort',
                  testId: 'album-toggle-order',
                  onSelect: () => void toggleOrder(album),
                },
                { id: 'copy', label: t('albumCopy.openButton'), icon: 'shares', testId: 'album-open-copy', onSelect: () => setCopyOpen(true) },
                { id: 'print', label: t('ownerPrint.action'), icon: 'print', testId: 'album-open-print', href: `/print?album=${encodeURIComponent(album.id)}` },
                { id: 'settings', label: t('mediaWs.albumSettings'), icon: 'info', testId: 'album-open-settings', onSelect: () => setSettingsOpen(true) },
              ]} />
          </div>
        </div>
        {album.description && <p className="album-description">{album.description}</p>}
        {notice && <p className="muted" role="status" data-testid="album-detail-notice">{notice}</p>}
        <AlbumSectionBar
          albumId={album.id}
          list={sections.list}
          selected={section}
          onSelect={selectSection}
          onChanged={sections.reload}
          onNotice={setNotice}
        />
      </header>

      {/* ONE heavy media surface at a time. While the content manager is open
          the album's wall is UNMOUNTED, not hidden: a hidden workspace would
          keep its pages, its decoded images, its observers and its handlers
          alive underneath a dialog that covers it. The identity (tab, filters)
          is owned by this page, so closing the manager returns to the same view
          — re-read, which is also what shows the curator's new order. */}
      {!contentOpen && (
        <MediaWorkspace
          source={source}
          identity={identity}
          onIdentityChange={onIdentityChange}
          searchPlaceholder={t('mediaWs.searchAlbum')}
          showPhotoPresentation
          refreshToken={uploadedToken}
          photoDestinations={photoDestinations}
          renderSectionMove={renderSectionMove}
          renderViewerTrailingActions={(fileItemId) => (
            <AlbumCoverViewerAction
              albumId={album.id}
              fileItemId={fileItemId}
              cover={{ version: album.version, coverFileItemId: album.coverFileItemId }}
              onChange={adoptCover}
              onNotice={setNotice}
              onUnauthorized={invalidateAuth}
            />
          )}
        />
      )}

      {shareOpen && (
        <AlbumSharePanel
          albumId={albumId}
          albumName={album.name}
          onClose={() => setShareOpen(false)}
          returnFocusRef={shareButtonRef}
        />
      )}

      {copyOpen && (
        <AlbumCopyPanel
          albumId={albumId}
          albumName={album.name}
          onClose={() => setCopyOpen(false)}
          returnFocusRef={overflowButtonRef}
        />
      )}

      {contentOpen && (
        <AlbumSharedContentPanel
          allowPhotoText={canParty}
          albumId={albumId}
          onClose={() => { setContentOpen(false); reloadSections(); }}
          returnFocusRef={overflowButtonRef}
        />
      )}

      {settingsOpen && (
        <AlbumSettingsPanel
          albumId={albumId}
          album={album}
          party={party}
          onAlbumUpdated={(updated) => setStatus({ kind: 'ready', album: updated, party })}
          onPartyUpdated={(updatedParty) => setStatus({ kind: 'ready', album, party: updatedParty })}
          onDeleted={() => navigate('/albums')}
          onClose={() => setSettingsOpen(false)}
          returnFocusRef={overflowButtonRef}
        />
      )}
    </section>
  );
}
