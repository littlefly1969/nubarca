import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router';
import { SharedAlbumDetailPage } from './SharedAlbumDetailPage';
import {
  AuthedWrapper, installFetchMock, jsonResponse, sharedItemsPage, type MockHandler,
} from '../test-utils';

// Subalbums on a member's album page: everybody who sees the album filters by
// them; only a curator (the server's canEdit) creates them or files photos.

beforeEach(() => {
  vi.spyOn(HTMLElement.prototype, 'getBoundingClientRect').mockImplementation(
    () => ({ width: 1024, height: 768, top: 0, left: 0, right: 1024, bottom: 768, x: 0, y: 0, toJSON: () => ({}) }) as DOMRect,
  );
  globalThis.ResizeObserver = class {
    observe() {}
    unobserve() {}
    disconnect() {}
  } as unknown as typeof ResizeObserver;
});

afterEach(() => { cleanup(); vi.unstubAllGlobals(); vi.restoreAllMocks(); });

const ALBUM = {
  albumId: 'alb-1', name: 'Vacanze', description: null, ownerDisplayName: 'Alice',
  role: 'viewer' as const, allowOriginalDownload: false, itemCount: 2, version: 1,
  canEdit: false, coverFileItemId: null as string | null, sortDirection: 'desc' as const,
};

const item = (id: string) => ({
  fileItemId: id, kind: 'image' as const,
  thumbnailUrl: `/api/shared-albums/alb-1/media/${id}/thumbnail`,
  previewUrl: `/api/shared-albums/alb-1/media/${id}/preview`,
  posterUrl: null, videoUrl: null, downloadUrl: null, albumItemId: `ai-${id}`,
  width: 4000, height: 3000, addedAt: '2026-07-01T00:00:00Z', canWithdraw: false,
});

const sections = (canEdit: boolean) => ({
  albumId: 'alb-1',
  sections: [{ id: 'sec-1', name: 'Spiaggia', isSystem: false, itemCount: 1 }],
  unsectionedCount: 1,
  canEdit,
});

function mock(album: Record<string, unknown>, canEdit: boolean, extra: Record<string, MockHandler> = {}) {
  const picks: string[] = [];
  const pickState = () => ({ version: 1, count: picks.length, stamp: picks.join('|') });
  return installFetchMock({
    'GET /api/shared-albums/alb-1': () => jsonResponse(album),
    'GET /api/shared-albums/alb-1/items': (req) => {
      const section = new URL(req.url, 'http://x').searchParams.get('section');
      return jsonResponse(sharedItemsPage(section === 'sec-1' ? [item('f1')] : [item('f1'), item('f2')]));
    },
    'GET /api/albums/alb-1/sections': () => jsonResponse(sections(canEdit)),
    'GET /api/shared-albums/alb-1/selection': () => jsonResponse(pickState()),
    'GET /api/shared-albums/alb-1/selection/ids': () => jsonResponse({ ids: picks, nextCursor: null, version: 1, count: picks.length }),
    'POST /api/shared-albums/alb-1/selection/items': ({ body }) => {
      picks.push(...(JSON.parse(body!) as { fileItemIds: string[] }).fileItemIds);
      return jsonResponse({ requested: 1, succeeded: 1, skipped: 0, ...pickState() });
    },
    'POST /api/shared-albums/alb-1/selection/clear': () => {
      picks.length = 0;
      return jsonResponse({ requested: 0, succeeded: 0, skipped: 0, ...pickState() });
    },
    ...extra,
  });
}

function renderPage(path = '/shared-albums/alb-1') {
  return render(
    <AuthedWrapper>
      <MemoryRouter initialEntries={[path]}>
        <Routes>
          <Route path="/shared-albums/:albumId" element={<SharedAlbumDetailPage />} />
        </Routes>
      </MemoryRouter>
    </AuthedWrapper>,
  );
}

describe('SharedAlbumDetailPage — subalbums', () => {
  it('lets a viewer filter by subalbum, with no edit affordance', async () => {
    const { calls } = mock(ALBUM, false);
    renderPage();
    const chip = await screen.findByRole('button', { name: /Spiaggia/ });
    expect(screen.getAllByTestId('album-section-chip').map((c) => c.textContent))
      .toEqual(['Tutte', 'Spiaggia1', 'Senza sottoalbum1']);
    expect(screen.queryByTestId('album-section-add')).not.toBeInTheDocument();

    await userEvent.click(chip);
    await waitFor(() => expect(calls.filter((c) => c.url.startsWith('/api/shared-albums/alb-1/items')).at(-1)!.url)
      .toContain('section=sec-1'));
    await waitFor(() => expect(screen.getAllByTestId('shared-media-tile')).toHaveLength(1));
    expect(screen.queryByTestId('album-section-rename')).not.toBeInTheDocument();

    await userEvent.click(screen.getAllByTestId('shared-media-pick')[0]);
    expect(screen.queryByTestId('shared-sel-section')).not.toBeInTheDocument();
  });

  it('opens on the subalbum named in the address', async () => {
    const { calls } = mock(ALBUM, false);
    renderPage('/shared-albums/alb-1?section=none');
    await screen.findAllByTestId('shared-media-tile');
    expect(calls.find((c) => c.url.startsWith('/api/shared-albums/alb-1/items'))!.url).toContain('section=none');
  });

  it('lets an Editor move the picks into a subalbum', async () => {
    const assigned: unknown[] = [];
    mock({ ...ALBUM, role: 'editor', canEdit: true }, true, {
      'POST /api/albums/alb-1/sections/assign': ({ body }) => {
        assigned.push(JSON.parse(body!));
        return jsonResponse({ requested: 1, moved: 1 });
      },
    });
    renderPage();
    expect(await screen.findByTestId('album-section-add')).toBeInTheDocument();
    await userEvent.click((await screen.findAllByTestId('shared-media-pick'))[1]);
    await userEvent.click(await screen.findByTestId('shared-sel-section'));

    const picker = await screen.findByTestId('album-section-picker');
    await userEvent.click(within(picker).getAllByTestId('album-section-destination')[0]);
    await userEvent.click(within(picker).getByTestId('album-section-move'));

    await waitFor(() => expect(assigned).toEqual([{ sectionId: 'sec-1', fileItemIds: ['f2'] }]));
    expect(await screen.findByTestId('shared-album-notice')).toHaveTextContent('1 foto spostata in «Spiaggia».');
  });

  it('closes an open viewer when the subalbum changes, instead of reopening it on the new list', async () => {
    mock(ALBUM, false);
    renderPage();
    const tiles = await screen.findAllByTestId('shared-media-tile');
    expect(tiles).toHaveLength(2);
    await userEvent.click(tiles[0]);
    expect(await screen.findByTestId('media-viewer-image'))
      .toHaveAttribute('src', '/api/shared-albums/alb-1/media/f1/preview');

    fireEvent.click(screen.getByRole('button', { name: /Spiaggia/ }));
    await waitFor(() => expect(screen.getAllByTestId('shared-media-tile')).toHaveLength(1));
    expect(screen.queryByTestId('media-viewer')).not.toBeInTheDocument();
  });
});
