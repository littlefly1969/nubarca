import { useCallback, useMemo, useState, type ReactNode } from 'react';
import {
  ApiError,
  withdrawSharedAlbumContribution,
  type SharedAlbumItem,
  type SharedAlbumItemKind,
} from '@nubarca/api-client';
import { useAuth } from '../auth/useAuth';
import { useI18n } from '../i18n';
import { MediaViewer, type MediaViewerItem } from '../components/MediaViewer';
import { MediaKindTabs } from '../media/workspace/MediaKindTabs';
import { useWallSentinel } from '../media/workspace/useWallSentinel';
import { useJustifiedWall } from '../media/layout/useJustifiedWall';
import { MEDIA_WALL_GAP_PX } from '../media/layout/mediaWallGeometry';
import type { JustifiedLayoutItem } from '../media/layout/computeJustifiedRows';
import { useSequencePlayback } from '../media/playback/useSequencePlayback';
import { useSharedAlbumItems } from './useSharedAlbumItems';
import { AlbumCoverViewerAction, type AlbumCoverState } from './AlbumCoverViewerAction';
import { useSharedAlbumSelection } from './useSharedAlbumSelection';
import type { AlbumExperienceCapabilities } from './albumCapabilities';

// The recipient's media browser for ONE shared album.
//
// It is the same browsing LANGUAGE as the owner's album — All / Photos / Videos,
// the same justified wall, the same full-screen viewer, the same Play — built
// from the same components, over a completely different authority. Every media
// URL here was built by the SERVER and is album-scoped; nothing in this file
// composes one from a file id, because a file id addresses the owner's library
// and this caller has no grant on it.
//
// What is absent is as deliberate as what is present. There is no metadata
// drawer, no exclude, no trash, no People, no similarity, no album membership
// editing — not disabled, absent, so no regression can turn one back on. The
// capability model decides the rest.
//
// A member does get a SELECTION, and it is their own: scoped to this album,
// held apart from their library selection, resumed on their other devices,
// never visible to anyone else, and gone the moment the membership is. It only
// offers what this membership may do with the picks (withdraw what is theirs).

// The kind tabs speak the workspace's vocabulary; the shared endpoint speaks
// 'all' | 'image' | 'video'. They agree today, and this states that they must.
const KIND_TAB_VALUES = { all: 'all', image: 'image', video: 'video' } as const;

interface Props {
  albumId: string;
  albumName: string;
  capabilities: AlbumExperienceCapabilities;
  // A withdrawal changed what the album contains; the page refreshes its header.
  onItemsChanged(): void;
  onNotice(message: string): void;
  // The album's cover and version, for a curator's «Set as album cover».
  cover?: { state: AlbumCoverState; onChange(next: AlbumCoverState): void };
  // The open subalbum: its id, 'none', or null for the whole album.
  section?: string | null;
  // «Move to subalbum» for the picks, supplied only to a curator. `done` closes
  // the chooser; a message means photos moved.
  renderSectionMove?(fileItemIds: string[], done: (message: string | null) => void): ReactNode;
}

export function SharedAlbumBrowser({
  albumId, albumName, capabilities, onItemsChanged, onNotice, cover, section = null, renderSectionMove,
}: Props) {
  const { t, tn } = useI18n();
  const { invalidateAuth } = useAuth();
  const [kind, setKind] = useState<SharedAlbumItemKind>('all');
  const [openIndex, setOpenIndex] = useState<number | null>(null);
  // Another subalbum (or album) is another list: an open viewer (and with it a
  // Play run) pointed at an index of the old one, so it closes — exactly as
  // changing the kind tab does. The picks stay: they are the member's own,
  // album-wide and synced, not a property of the subalbum on screen.
  const listKey = `${albumId}/${section ?? ''}`;
  const [shownList, setShownList] = useState(listKey);
  if (shownList !== listKey) {
    setShownList(listKey);
    setOpenIndex(null);
  }

  const wall = useSharedAlbumItems(albumId, kind, invalidateAuth, section);
  const [sectionMoveIds, setSectionMoveIds] = useState<string[] | null>(null);
  const { items } = wall;

  const { store: picks, snapshot: picked } = useSharedAlbumSelection(albumId, {
    sync: capabilities.personalSelection,
    // Revoked or deleted: the picks are forgotten on screen and the wall
    // re-reads, which then shows the album as unavailable.
    onGone: () => { setOpenIndex(null); wall.refresh(); },
    onUnauthorized: invalidateAuth,
  });
  const [withdrawing, setWithdrawing] = useState(false);
  // Only what this member contributed and the wall has loaded can be withdrawn;
  // the server checks each one again.
  const withdrawable = useMemo(
    () => items.filter((i) => i.canWithdraw && picked.set.has(i.fileItemId)),
    [items, picked],
  );

  const setSentinelNode = useWallSentinel({
    ready: wall.phase.kind === 'ready',
    hasMore: wall.hasMore,
    loadMore: wall.loadMore,
  });

  // The SAME justified geometry as the library and album walls: every full row
  // spans the container exactly and each tile keeps its real aspect ratio.
  const layoutItems = useMemo<JustifiedLayoutItem[]>(
    () => items.map((item, index) => ({
      id: item.fileItemId,
      originalIndex: index,
      aspectRatio: item.width && item.height ? item.width / item.height : 1,
    })),
    [items],
  );
  const { ref: wallRef, measured, rows } = useJustifiedWall(layoutItems);

  // Play walks the CURRENT sequence — the active kind tab — so "Videos, then
  // Play" plays the videos and nothing else.
  const kindAtIndex = useCallback((i: number) => items[i]?.kind, [items]);
  const openAt = useCallback((i: number) => setOpenIndex(i), []);
  const play = useSequencePlayback({
    count: items.length,
    index: openIndex,
    kindAt: kindAtIndex,
    onOpen: openAt,
    onIndexChange: openAt,
    hasMore: wall.hasMore,
    onNeedMore: wall.loadMore,
  });

  // Every URL comes from the server's own item shape. There is deliberately no
  // branch that falls back to an owner route when one of them is null.
  const viewerItems = useMemo<MediaViewerItem[]>(
    () => items.map((item, index) => ({
      id: item.fileItemId,
      sources: {
        kind: 'albumScoped',
        previewUrl: item.previewUrl,
        posterUrl: item.posterUrl,
        videoUrl: item.videoUrl,
        downloadUrl: item.downloadUrl,
      },
      // A shared item carries NO file name by design — a filename is
      // owner-authored free text that can hold a person's name. The viewer needs
      // something to announce, so it announces the POSITION in the album.
      name: t('sharedAlbum.itemPosition', { index: index + 1, total: items.length }),
      displayName: t('sharedAlbum.itemPosition', { index: index + 1, total: items.length }),
      kind: item.kind,
    })),
    [items, t],
  );

  const withdraw = useCallback(async (item: SharedAlbumItem) => {
    if (!window.confirm(t('sharedAlbum.confirmWithdraw'))) return;
    try {
      await withdrawSharedAlbumContribution(albumId, item.fileItemId);
      setOpenIndex(null);
      wall.refresh();
      onItemsChanged();
    } catch (err) {
      if (err instanceof ApiError && err.status === 401) { invalidateAuth(); return; }
      // Already gone — the owner removed it, or a second tab withdrew it.
      // Reload to the truth rather than reporting a failure for a no-op.
      if (err instanceof ApiError && err.status === 404) {
        onNotice(t('sharedAlbum.itemGone'));
        setOpenIndex(null);
        wall.refresh();
        onItemsChanged();
        return;
      }
      onNotice(t('sharedAlbum.withdrawError'));
    }
  }, [albumId, invalidateAuth, onItemsChanged, onNotice, t, wall]);

  const withdrawPicked = async () => {
    const targets = withdrawable;
    if (targets.length === 0 || withdrawing) return;
    if (!window.confirm(tn(targets.length, 'sharedAlbum.confirmWithdrawSelected'))) return;
    setWithdrawing(true);
    const done: string[] = [];
    try {
      for (const item of targets) {
        try {
          await withdrawSharedAlbumContribution(albumId, item.fileItemId);
          done.push(item.fileItemId);
        } catch (err) {
          if (err instanceof ApiError && err.status === 401) { invalidateAuth(); return; }
          // Already gone counts as withdrawn; anything else stays picked.
          if (err instanceof ApiError && err.status === 404) done.push(item.fileItemId);
        }
      }
    } finally {
      setWithdrawing(false);
      picks.remove(done);
      if (done.length > 0) { wall.refresh(); onItemsChanged(); }
      onNotice(done.length === targets.length
        ? tn(done.length, 'sharedAlbum.withdrawnSelected')
        : t('sharedAlbum.withdrawnPartial', { done: done.length, total: targets.length }));
    }
  };

  if (wall.phase.kind === 'unavailable') {
    return (
      <p className="empty-state" data-testid="shared-album-unavailable" role="status">
        {t('sharedAlbum.unavailable')}
      </p>
    );
  }

  const isEmpty = items.length === 0 && wall.phase.kind !== 'loading';

  return (
    <>
      <div className="ws-sticky-chrome" data-testid="shared-album-chrome">
        <div className="ws-kind-row">
          <MediaKindTabs
            value={KIND_TAB_VALUES[kind]}
            onChange={(next) => {
              // Changing what is on screen changes what Play would play, so a
              // run in progress ends with the sequence it was playing.
              play.stop();
              setOpenIndex(null);
              setKind(next as SharedAlbumItemKind);
            }}
            panelId="shared-album-panel"
            counts={{ all: wall.total, image: wall.photoCount, video: wall.videoCount }}
          />
          {capabilities.play && (
            <button
              type="button"
              className="row-action album-play-button"
              data-testid="album-play"
              disabled={items.length === 0}
              onClick={() => play.start(0)}
            >
              {t('albumPlay.start')}
            </button>
          )}
        </div>
      </div>

      <div id="shared-album-panel" role="tabpanel" aria-labelledby={`media-kind-tab-${KIND_TAB_VALUES[kind]}`}>
        {wall.phase.kind === 'loading' && <p className="muted" role="status">{t('mediaWs.loading')}</p>}

        {wall.phase.kind === 'error' && (
          <div className="folder-error" role="alert">
            {t('sharedAlbum.loadError')}
            <button type="button" className="retry-button" onClick={wall.refresh}>
              {t('common.tryAgain')}
            </button>
          </div>
        )}

        {isEmpty && wall.phase.kind !== 'error' && (
          <p className="empty-state" data-testid="shared-album-empty">
            {kind === 'image'
              ? t('mediaWs.emptyPhotos')
              : kind === 'video' ? t('mediaWs.emptyVideos') : t('sharedAlbum.empty')}
          </p>
        )}

        {items.length > 0 && (
          <>
            <p className="muted">{tn(wall.total, 'albums.itemsCount')}</p>
            <div
              className="shared-media-wall"
              ref={wallRef}
              role="list"
              aria-label={t('sharedAlbum.wallAria', { name: albumName })}
              data-testid="shared-album-items"
              data-picking={picked.ids.length > 0}
              aria-busy={measured ? undefined : true}
            >
              {rows.map((row) => (
                <div
                  key={row.key}
                  className="shared-media-row"
                  style={{ height: `${row.height}px`, gap: `${MEDIA_WALL_GAP_PX}px` }}
                >
                  {row.items.map((tile) => {
                    const item = items[tile.originalIndex];
                    const isPicked = picked.set.has(item.fileItemId);
                    return (
                      <div
                        key={tile.id}
                        className="shared-media-cell"
                        data-picked={isPicked}
                        style={{ width: `${tile.width}px`, height: `${tile.height}px` }}
                      >
                      <button
                        type="button"
                        className="shared-media-tile"
                        data-testid="shared-media-tile"
                        aria-label={t('sharedAlbum.openItem', {
                          index: tile.originalIndex + 1, total: items.length,
                        })}
                        onClick={() => setOpenIndex(tile.originalIndex)}
                      >
                        <img
                          src={item.kind === 'video'
                            ? (item.posterUrl ?? item.thumbnailUrl)
                            : item.thumbnailUrl}
                          alt=""
                          loading="lazy"
                        />
                        {item.kind === 'video' && (
                          <span className="shared-media-video-badge" aria-hidden="true">▶</span>
                        )}
                        {/* Which of these are mine, so "withdraw" is never a
                            guess. Discreet: no contributor identity is shown to
                            a member — that provenance is the owner's surface. */}
                        {item.canWithdraw && (
                          <span className="shared-media-mine-badge" data-testid="shared-media-mine">
                            {t('sharedAlbum.mine')}
                          </span>
                        )}
                      </button>
                      {capabilities.personalSelection && (
                        <button
                          type="button"
                          className="media-tile__select shared-media-pick"
                          data-testid="shared-media-pick"
                          aria-pressed={isPicked}
                          aria-label={t(isPicked ? 'sharedAlbum.unpickAria' : 'sharedAlbum.pickAria', {
                            index: tile.originalIndex + 1, total: items.length,
                          })}
                          onClick={() => picks.toggle(item.fileItemId)}
                        >
                          <span aria-hidden="true">{isPicked ? '✓' : ''}</span>
                        </button>
                      )}
                      </div>
                    );
                  })}
                </div>
              ))}
            </div>

            <div className="gallery-scroll-footer">
              {wall.hasMore && (
                <div ref={setSentinelNode} className="gallery-scroll-sentinel" aria-hidden="true" />
              )}
              <p className="muted" role="status" aria-live="polite">
                {wall.phase.kind === 'loadingMore' ? t('mediaWs.loadingMore') : ''}
              </p>
            </div>
          </>
        )}
      </div>

      {/* No print action: album membership carries no print grant (owner print
          takes only the owner's own files, and AlbumShareAccess.CanPrint lives on
          an email + second-factor share link). Offering one here would widen what
          a member may do with files that are not theirs. */}
      {capabilities.personalSelection && picked.ids.length > 0 && (
        <div
          className="shared-album-selection-bar"
          role="region"
          aria-label={t('sharedAlbum.selectionAria')}
          data-testid="shared-album-selection-bar"
        >
          <span data-testid="shared-album-selection-count">
            {tn(picked.ids.length, 'sharedAlbum.pickedCount')}
          </span>
          <span className="muted">{t('sharedAlbum.selectionPrivate')}</span>
          {capabilities.withdrawOwnContribution && withdrawable.length > 0 && (
            <button
              type="button"
              className="row-action"
              data-testid="shared-sel-withdraw"
              disabled={withdrawing}
              onClick={() => void withdrawPicked()}
            >
              {tn(withdrawable.length, 'sharedAlbum.withdrawSelected')}
            </button>
          )}
          {renderSectionMove && (
            <button
              type="button"
              className="row-action"
              data-testid="shared-sel-section"
              disabled={withdrawing}
              onClick={() => setSectionMoveIds([...picked.ids])}
            >
              {t('albumSections.moveAction')}
            </button>
          )}
          <button
            type="button"
            className="row-action"
            data-testid="shared-sel-clear"
            disabled={withdrawing}
            onClick={() => picks.clear()}
          >
            {t('sharedAlbum.clearPicks')}
          </button>
        </div>
      )}

      {sectionMoveIds !== null && renderSectionMove?.(sectionMoveIds, (message) => {
        setSectionMoveIds(null);
        if (message === null) return;
        picks.clear();
        wall.refresh();
        onNotice(message);
      })}

      {openIndex !== null && viewerItems[openIndex] !== undefined && (
        <MediaViewer
          items={viewerItems}
          index={openIndex}
          onClose={() => setOpenIndex(null)}
          onIndexChange={setOpenIndex}
          onNearEnd={wall.loadMore}
          // A recipient has no metadata document and casts nothing: those
          // controls do not exist here rather than being disabled.
          capabilities={{ metadata: false, cast: false, download: capabilities.download, subjectCutout: false }}
          renderActions={(viewerItem) => {
            const item = items.find((i) => i.fileItemId === viewerItem.id);
            if (item === undefined) return null;
            const isPicked = picked.set.has(item.fileItemId);
            return (
              <>
                {capabilities.personalSelection && (
                  <button
                    type="button"
                    data-testid="shared-viewer-select"
                    aria-pressed={isPicked}
                    onClick={() => picks.toggle(item.fileItemId)}
                  >
                    {isPicked ? t('sharedAlbum.picked') : t('sharedAlbum.pick')}
                  </button>
                )}
                {capabilities.withdrawOwnContribution && item.canWithdraw && (
                  <button
                    type="button"
                    data-testid="shared-withdraw"
                    aria-label={t('sharedAlbum.withdrawAria')}
                    onClick={() => void withdraw(item)}
                  >
                    {t('sharedAlbum.withdraw')}
                  </button>
                )}
                {/* Rendered only when the SERVER supplied a download URL for
                    this item. Viewing and downloading the original are
                    different capabilities, and this is the second one. */}
                {item.downloadUrl !== null && (
                  <a
                    className="media-viewer-download-action"
                    href={item.downloadUrl}
                    data-testid="shared-download"
                    aria-label={t('common.download')}
                    // No referrer: the album-scoped URL should not travel to
                    // anything the download navigation might touch.
                    rel="noreferrer"
                  >
                    ⤓
                  </a>
                )}
              </>
            );
          }}
          // Deliberately the LAST action, and only for somebody the server
          // lets curate this album.
          renderTrailingActions={capabilities.curateContent && cover
            ? (viewerItem) => (
              <AlbumCoverViewerAction
                albumId={albumId}
                fileItemId={viewerItem.id}
                cover={cover.state}
                onChange={cover.onChange}
                onNotice={onNotice}
                onUnauthorized={invalidateAuth}
              />
            )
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
        />
      )}
    </>
  );
}
