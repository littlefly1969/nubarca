import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { cleanup, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router';
import { AlbumDetailPage } from './AlbumDetailPage';
import { AuthedWrapper, installFetchMock, jsonResponse, type MockHandler } from '../test-utils';

// Subalbums on the owner's album page: the chip row narrows the wall (every
// wall request carries `section`), the curator creates/renames/deletes them,
// and «Move to subalbum» files the picks.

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

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

const album = {
  id: 'album-1', name: 'My Album', description: null,
  showOnTv: false, createdAt: '2025-07-01T10:00:00Z', updatedAt: '2025-07-01T10:00:00Z',
  sortDirection: 'desc', version: 3, coverFileItemId: null as string | null,
};
const partyOff = {
  albumId: 'album-1', showOnTv: false, partyMode: false, partyUrl: null,
  uploadEnabled: false, uploadUrl: null, requireUploadApproval: false,
};
const photo = (id: string) => ({
  id, kind: 'image', name: `${id}.jpg`, title: null, displayName: `${id}.jpg`,
  mimeType: 'image/jpeg', sizeBytes: 1000, width: 100, height: 100,
  createdAt: '2025-07-02T08:00:00Z', updatedAt: null, takenAt: null,
  favorite: false, rating: null, thumbnailUrl: `/api/files/${id}/thumbnail?size=small`,
  occurrenceCount: 1, hasDuplicates: false, hasGps: null,
});
const page = (ids: string[]) => ({
  items: ids.map(photo), limit: 50, count: ids.length, nextCursor: null, hasMore: false,
  total: ids.length, photoCount: ids.length, videoCount: 0,
});
const sectionList = (canEdit: boolean, sections = [
  { id: 'sec-1', name: 'Cerimonia', isSystem: false, itemCount: 3 },
  { id: 'sec-2', name: 'Festa', isSystem: false, itemCount: 5 },
]) => ({ albumId: 'album-1', sections, unsectionedCount: 2, canEdit });

function handlers(extra: Record<string, MockHandler> = {}): Record<string, MockHandler> {
  return {
    'GET /api/albums/album-1': () => jsonResponse(album),
    'GET /api/albums/album-1/party-settings': () => jsonResponse(partyOff),
    'GET /api/albums/album-1/media': (req) => {
      const section = new URL(req.url, 'http://x').searchParams.get('section');
      return jsonResponse(page(section === 'sec-1' ? ['in-section'] : ['a', 'b']));
    },
    'GET /api/albums/album-1/media/navigation': () => jsonResponse({ buckets: [] }),
    'GET /api/albums/album-1/sections': () => jsonResponse(sectionList(true)),
    ...extra,
  };
}

function renderPage(path = '/albums/album-1') {
  return render(
    <AuthedWrapper>
      <MemoryRouter initialEntries={[path]}>
        <Routes>
          <Route path="/albums/:albumId" element={<AlbumDetailPage />} />
        </Routes>
      </MemoryRouter>
    </AuthedWrapper>,
  );
}

const chips = () => screen.getAllByTestId('album-section-chip');

describe('AlbumDetailPage — subalbums', () => {
  it('shows All, one chip per subalbum with its count, and No subalbum', async () => {
    installFetchMock(handlers());
    renderPage();
    await screen.findByText('a.jpg');
    await waitFor(() => expect(chips()).toHaveLength(4));
    expect(chips().map((c) => c.textContent)).toEqual(['Tutte', 'Cerimonia3', 'Festa5', 'Senza sottoalbum2']);
    expect(chips()[0]).toHaveAttribute('aria-pressed', 'true');
    expect(screen.getByTestId('album-section-add')).toHaveTextContent('+ Sottoalbum');
  });

  it('narrows every wall request to the chosen subalbum', async () => {
    const { calls } = installFetchMock(handlers());
    renderPage();
    await screen.findByText('a.jpg');
    await userEvent.click(await screen.findByRole('button', { name: /Cerimonia/ }));
    expect(await screen.findByText('in-section.jpg')).toBeInTheDocument();
    const wallReads = calls.filter((c) => c.url.startsWith('/api/albums/album-1/media?'));
    expect(wallReads.at(-1)!.url).toContain('section=sec-1');

    await userEvent.click(screen.getByRole('button', { name: /Senza sottoalbum/ }));
    await waitFor(() => expect(calls.filter((c) => c.url.startsWith('/api/albums/album-1/media?')).at(-1)!.url)
      .toContain('section=none'));
  });

  it('opens on the subalbum named in the address', async () => {
    const { calls } = installFetchMock(handlers());
    renderPage('/albums/album-1?section=sec-1');
    expect(await screen.findByText('in-section.jpg')).toBeInTheDocument();
    expect(calls.find((c) => c.url.startsWith('/api/albums/album-1/media?'))!.url).toContain('section=sec-1');
  });

  it('creates, renames and deletes a subalbum', async () => {
    const writes: string[] = [];
    installFetchMock(handlers({
      'POST /api/albums/album-1/sections': ({ body }) => {
        writes.push(`create:${(JSON.parse(body!) as { name: string }).name}`);
        return jsonResponse({ id: 'sec-3', name: 'Torta', isSystem: false, itemCount: 0 });
      },
      'PATCH /api/albums/album-1/sections/sec-1': ({ body }) => {
        writes.push(`rename:${(JSON.parse(body!) as { name: string }).name}`);
        return jsonResponse({ id: 'sec-1', name: 'Rito', isSystem: false, itemCount: 3 });
      },
      'DELETE /api/albums/album-1/sections/sec-1': () => {
        writes.push('delete');
        return new Response(null, { status: 204 });
      },
    }));
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);
    renderPage();
    await screen.findByText('a.jpg');

    await userEvent.click(await screen.findByTestId('album-section-add'));
    await userEvent.type(screen.getByTestId('album-section-name'), 'Torta');
    await userEvent.click(screen.getByTestId('album-section-save'));
    await waitFor(() => expect(writes).toEqual(['create:Torta']));

    await userEvent.click(screen.getByRole('button', { name: /Cerimonia/ }));
    await userEvent.click(screen.getByTestId('album-section-rename'));
    const input = screen.getByTestId('album-section-name');
    expect(input).toHaveValue('Cerimonia');
    await userEvent.clear(input);
    await userEvent.type(input, 'Rito');
    await userEvent.click(screen.getByTestId('album-section-save'));
    await waitFor(() => expect(writes).toEqual(['create:Torta', 'rename:Rito']));

    await userEvent.click(screen.getByTestId('album-section-delete'));
    expect(confirm.mock.calls[0][0]).toContain('Le foto restano nell\'album');
    await waitFor(() => expect(writes).toEqual(['create:Torta', 'rename:Rito', 'delete']));
    expect(await screen.findByTestId('album-detail-notice')).toHaveTextContent('Sottoalbum eliminato');
  });

  it('reports a duplicate name', async () => {
    installFetchMock(handlers({
      'POST /api/albums/album-1/sections': () => jsonResponse({ error: 'duplicate_name' }, 409),
    }));
    renderPage();
    await userEvent.click(await screen.findByTestId('album-section-add'));
    await userEvent.type(screen.getByTestId('album-section-name'), 'Festa');
    await userEvent.click(screen.getByTestId('album-section-save'));
    expect(await screen.findByTestId('album-section-error'))
      .toHaveTextContent('Esiste già un sottoalbum con questo nome.');
  });

  it('moves the picks into a subalbum from the selection', async () => {
    const assigned: unknown[] = [];
    installFetchMock(handlers({
      'POST /api/albums/album-1/sections/assign': ({ body }) => {
        assigned.push(JSON.parse(body!));
        return jsonResponse({ requested: 2, moved: 2 });
      },
    }));
    renderPage();
    await screen.findByText('a.jpg');
    await screen.findByTestId('album-section-add');
    const controls = screen.getAllByTestId('media-select-control');
    await userEvent.click(controls[0]);
    await userEvent.click(controls[1]);
    await userEvent.click(screen.getByTestId('media-sel-move-to'));
    await userEvent.click(await screen.findByTestId('media-sel-album-section'));

    const picker = await screen.findByTestId('album-section-picker');
    const destinations = within(picker).getAllByTestId('album-section-destination');
    expect(destinations.map((d) => d.textContent)).toEqual(['Cerimonia3', 'Festa5', 'Nessun sottoalbum']);
    await userEvent.click(destinations[1]);
    await userEvent.click(within(picker).getByTestId('album-section-move'));

    await waitFor(() => expect(assigned).toEqual([{ sectionId: 'sec-2', fileItemIds: ['a', 'b'] }]));
    expect(await screen.findByTestId('ws-notice')).toHaveTextContent('2 foto spostate in «Festa».');
    expect(screen.queryByTestId('album-section-picker')).not.toBeInTheDocument();
  });

  it('shows a viewer the subalbums to filter by, and nothing to edit', async () => {
    installFetchMock(handlers({
      'GET /api/albums/album-1/sections': () => jsonResponse(sectionList(false)),
    }));
    renderPage();
    await screen.findByText('a.jpg');
    await waitFor(() => expect(chips()).toHaveLength(4));
    expect(screen.queryByTestId('album-section-add')).not.toBeInTheDocument();
    await userEvent.click(screen.getByRole('button', { name: /Cerimonia/ }));
    expect(screen.queryByTestId('album-section-rename')).not.toBeInTheDocument();
    expect(screen.queryByTestId('album-section-delete')).not.toBeInTheDocument();

    await userEvent.click(screen.getAllByTestId('media-select-control')[0]);
    await userEvent.click(screen.getByTestId('media-sel-move-to'));
    expect(screen.queryByTestId('media-sel-album-section')).not.toBeInTheDocument();
  });

  it('hides the row when there is nothing to filter and nothing to edit', async () => {
    installFetchMock(handlers({
      'GET /api/albums/album-1/sections': () => jsonResponse(sectionList(false, [])),
    }));
    renderPage();
    await screen.findByText('a.jpg');
    expect(screen.queryByTestId('album-sections')).not.toBeInTheDocument();
  });

  it('offers only «+ Subalbum» on an album without subalbums', async () => {
    installFetchMock(handlers({
      'GET /api/albums/album-1/sections': () => jsonResponse(sectionList(true, [])),
    }));
    renderPage();
    expect(await screen.findByTestId('album-section-add')).toBeInTheDocument();
    expect(screen.queryAllByTestId('album-section-chip')).toHaveLength(0);
  });
});
