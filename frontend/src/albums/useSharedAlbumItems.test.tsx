import { afterEach, describe, expect, it, vi } from 'vitest';
import { act, cleanup, renderHook, waitFor } from '@testing-library/react';
import type { ReactNode } from 'react';
import { AuthedWrapper, installFetchMock, jsonResponse, sharedItemsPage } from '../test-utils';
import { useSharedAlbumItems } from './useSharedAlbumItems';
import { useAlbumSections } from './AlbumSectionBar';

// What these defend: a page (or a subalbum list) asked for under one album or
// subalbum never lands on the screen of another. The fetch mock does not honour
// AbortSignal, so these also prove the hooks ignore a late answer on their own.

afterEach(() => { cleanup(); vi.unstubAllGlobals(); vi.restoreAllMocks(); });

function deferred<T>() {
  let resolve!: (value: T) => void;
  let reject!: (reason: unknown) => void;
  const promise = new Promise<T>((res, rej) => { resolve = res; reject = rej; });
  return { promise, resolve, reject };
}

const item = (id: string) => ({
  fileItemId: id, kind: 'image' as const,
  thumbnailUrl: `/t/${id}`, previewUrl: `/p/${id}`, posterUrl: null, videoUrl: null, downloadUrl: null,
  albumItemId: `ai-${id}`, width: 4, height: 3, addedAt: '2026-07-01T00:00:00Z', canWithdraw: false,
});

const params = (url: string) => new URL(url, 'http://x').searchParams;

describe('useSharedAlbumItems — subalbum change while a next page is in flight', () => {
  function setup(pages: Record<string, () => Response | Promise<Response>>) {
    const fetch = installFetchMock({
      'GET /api/shared-albums/alb-1/items': (req) => {
        const q = params(req.url);
        const key = `${q.get('section') ?? 'all'}:${q.get('cursor') ?? ''}`;
        const page = pages[key];
        if (!page) throw new Error(`unexpected page ${key}`);
        return page();
      },
    });
    const onAuthError = vi.fn();
    const hook = renderHook(
      ({ section }: { section: string | null }) => useSharedAlbumItems('alb-1', 'all', onAuthError, section),
      { initialProps: { section: null as string | null } },
    );
    return { fetch, hook };
  }

  it('drops the old subalbum page that answers after the switch', async () => {
    const oldMore = deferred<Response>();
    const { fetch, hook } = setup({
      'all:': () => jsonResponse(sharedItemsPage([item('a1')], { nextCursor: 'c1', total: 2 })),
      'all:c1': () => oldMore.promise,
      'sec-1:': () => jsonResponse(sharedItemsPage([item('s1')])),
    });
    await waitFor(() => expect(hook.result.current.phase.kind).toBe('ready'));

    act(() => hook.result.current.loadMore());
    expect(hook.result.current.phase.kind).toBe('loadingMore');
    const moreCall = fetch.calls.find((c) => params(c.url).get('cursor') === 'c1')!;

    hook.rerender({ section: 'sec-1' });
    await waitFor(() => expect(hook.result.current.items.map((i) => i.fileItemId)).toEqual(['s1']));
    // The page of the previous subalbum was aborted ...
    expect(moreCall.init?.signal?.aborted).toBe(true);

    // ... and, answering anyway, changes nothing: not the items, the cursor or the phase.
    await act(async () => {
      oldMore.resolve(jsonResponse(sharedItemsPage([item('a2')], { nextCursor: 'c2', total: 2 })));
      await oldMore.promise;
    });
    expect(hook.result.current.items.map((i) => i.fileItemId)).toEqual(['s1']);
    expect(hook.result.current.hasMore).toBe(false);
    expect(hook.result.current.phase.kind).toBe('ready');
    expect(hook.result.current.total).toBe(1);
  });

  it('ignores a late failure of the old page', async () => {
    const oldMore = deferred<Response>();
    const { hook } = setup({
      'all:': () => jsonResponse(sharedItemsPage([item('a1')], { nextCursor: 'c1' })),
      'all:c1': () => oldMore.promise,
      'sec-1:': () => jsonResponse(sharedItemsPage([item('s1')])),
    });
    await waitFor(() => expect(hook.result.current.phase.kind).toBe('ready'));
    act(() => hook.result.current.loadMore());
    hook.rerender({ section: 'sec-1' });
    await waitFor(() => expect(hook.result.current.items.map((i) => i.fileItemId)).toEqual(['s1']));

    await act(async () => {
      oldMore.resolve(jsonResponse({ error: 'boom' }, 500));
      await oldMore.promise;
    });
    expect(hook.result.current.phase.kind).toBe('ready');
  });

  it('lets the new subalbum page while the old one is still out, and the old answer does not free a second request', async () => {
    const oldMore = deferred<Response>();
    const newMore = deferred<Response>();
    const { fetch, hook } = setup({
      'all:': () => jsonResponse(sharedItemsPage([item('a1')], { nextCursor: 'c1' })),
      'all:c1': () => oldMore.promise,
      'sec-1:': () => jsonResponse(sharedItemsPage([item('s1')], { nextCursor: 'd1' })),
      'sec-1:d1': () => newMore.promise,
    });
    await waitFor(() => expect(hook.result.current.phase.kind).toBe('ready'));
    act(() => hook.result.current.loadMore());
    hook.rerender({ section: 'sec-1' });
    await waitFor(() => expect(hook.result.current.items.map((i) => i.fileItemId)).toEqual(['s1']));

    act(() => hook.result.current.loadMore());
    const pageCalls = () => fetch.calls.filter((c) => params(c.url).has('cursor')).length;
    expect(pageCalls()).toBe(2);

    // The old answer's `finally` must not release the new page's guard.
    await act(async () => {
      oldMore.resolve(jsonResponse(sharedItemsPage([item('a2')])));
      await oldMore.promise;
    });
    act(() => hook.result.current.loadMore());
    expect(pageCalls()).toBe(2);

    await act(async () => {
      newMore.resolve(jsonResponse(sharedItemsPage([item('s2')])));
      await newMore.promise;
    });
    await waitFor(() => expect(hook.result.current.items.map((i) => i.fileItemId)).toEqual(['s1', 's2']));
    expect(hook.result.current.phase.kind).toBe('ready');
  });
});

describe('useAlbumSections — album change', () => {
  const list = (albumId: string, name: string) => ({
    albumId, sections: [{ id: `${albumId}-s`, name, isSystem: false, itemCount: 1 }],
    unsectionedCount: 0, canEdit: false,
  });
  const wrapper = ({ children }: { children: ReactNode }) => <AuthedWrapper>{children}</AuthedWrapper>;

  it('never shows the previous album’s subalbums, and ignores a late answer for it', async () => {
    const a = deferred<Response>();
    const b = deferred<Response>();
    let aCalls = 0;
    installFetchMock({
      'GET /api/albums/alb-a/sections': () => (aCalls++ === 0 ? jsonResponse(list('alb-a', 'A')) : a.promise),
      'GET /api/albums/alb-b/sections': () => b.promise,
    });
    const hook = renderHook(({ albumId }: { albumId: string }) => useAlbumSections(albumId), {
      wrapper, initialProps: { albumId: 'alb-a' },
    });
    await waitFor(() => expect(hook.result.current.list?.sections[0].name).toBe('A'));

    // Re-read A (now slow), then move to B before either answers.
    act(() => hook.result.current.reload());
    hook.rerender({ albumId: 'alb-b' });
    expect(hook.result.current.list).toBeNull();

    await act(async () => { b.resolve(jsonResponse(list('alb-b', 'B'))); await b.promise; });
    await waitFor(() => expect(hook.result.current.list?.sections[0].name).toBe('B'));

    await act(async () => { a.resolve(jsonResponse(list('alb-a', 'A late'))); await a.promise; });
    expect(hook.result.current.list?.sections[0].name).toBe('B');
  });

  it('hides the row when the new album’s list cannot be read', async () => {
    installFetchMock({
      'GET /api/albums/alb-a/sections': () => jsonResponse(list('alb-a', 'A')),
      'GET /api/albums/alb-b/sections': () => jsonResponse({ error: 'boom' }, 500),
    });
    const hook = renderHook(({ albumId }: { albumId: string }) => useAlbumSections(albumId), {
      wrapper, initialProps: { albumId: 'alb-a' },
    });
    await waitFor(() => expect(hook.result.current.list?.sections[0].name).toBe('A'));

    hook.rerender({ albumId: 'alb-b' });
    expect(hook.result.current.list).toBeNull();
    // The failed read settles and the row stays hidden.
    await act(async () => { await new Promise((r) => setTimeout(r, 0)); });
    expect(hook.result.current.list).toBeNull();
  });
});
