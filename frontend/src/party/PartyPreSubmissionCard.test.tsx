import { StrictMode } from 'react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { AnonWrapper, installFetchMock, jsonResponse } from '../test-utils';
import { PartyPreSubmissionCard } from './PartyPreSubmissionCard';

/**
 * The invitation's "send us your photos before the party" card.
 *
 * What these defend:
 *   * the card exists only when the host offers it (server says `open`);
 *   * a guest sees what they picked before sending, and a pick larger than
 *     what is left is trimmed with a word instead of refused at the end;
 *   * both doors (personal invitation, generic link) post to their own path.
 */
beforeEach(() => {
  let n = 0;
  vi.stubGlobal('URL', Object.assign(URL, {
    createObjectURL: vi.fn(() => `blob:pick-${++n}`),
    revokeObjectURL: vi.fn(),
  }));
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

const photo = (name: string) => new File(['x'], name, { type: 'image/jpeg' });

describe('PartyPreSubmissionCard', () => {
  it('renders nothing while the host offers no upload', async () => {
    const fetch = installFetchMock({
      'GET /api/party/tok/presubmissions': () => jsonResponse({ open: false, max: 0, used: 0, remaining: 0 }),
    });
    const { container } = render(<AnonWrapper><PartyPreSubmissionCard door={{ kind: 'party', token: 'tok' }} /></AnonWrapper>);
    await waitFor(() => expect(fetch.calls.length).toBe(1));
    expect(container.querySelector('[data-testid="party-presubmit"]')).toBeNull();
  });

  it('trims a pick to what is left, previews it and sends it', async () => {
    const fetch = installFetchMock({
      'GET /api/party-invitations/inv/presubmissions': () => jsonResponse({ open: true, max: 3, used: 1, remaining: 2 }),
      'POST /api/party-invitations/inv/presubmissions': () =>
        jsonResponse({ accepted: 2, rejected: 0, quotaRejected: 0, remaining: 0 }),
    });
    render(<AnonWrapper><PartyPreSubmissionCard door={{ kind: 'invitation', token: 'inv' }} /></AnonWrapper>);

    const input = await screen.findByTestId('party-presubmit-input');
    fireEvent.change(input, { target: { files: [photo('a.jpg'), photo('b.jpg'), photo('c.jpg')] } });

    const picks = await screen.findByTestId('party-presubmit-picks');
    expect(picks.querySelectorAll('li')).toHaveLength(2);
    expect(screen.getByTestId('party-presubmit-notice')).toBeTruthy();

    fireEvent.click(screen.getByTestId('party-presubmit-send'));
    await waitFor(() =>
      expect(fetch.calls.some((c) => c.method === 'POST' && c.url.includes('/api/party-invitations/inv/presubmissions'))).toBe(true));
    await waitFor(() => expect(screen.queryByTestId('party-presubmit-picks')).toBeNull());
    expect(screen.queryByTestId('party-presubmit-choose')).toBeNull();
  });

  it('says the door has closed when the server refuses the send', async () => {
    installFetchMock({
      'GET /api/party/tok/presubmissions': () => jsonResponse({ open: true, max: 5, used: 0, remaining: 5 }),
      'POST /api/party/tok/presubmissions': () => jsonResponse({ error: 'not_found' }, 404),
    });
    render(<AnonWrapper><PartyPreSubmissionCard door={{ kind: 'party', token: 'tok' }} /></AnonWrapper>);
    fireEvent.change(await screen.findByTestId('party-presubmit-input'), { target: { files: [photo('a.jpg')] } });
    fireEvent.click(await screen.findByTestId('party-presubmit-send'));
    const notice = await screen.findByTestId('party-presubmit-notice');
    expect(notice.textContent).toMatch(/\S/);
    expect(screen.getByTestId('party-presubmit-picks')).toBeTruthy();
  });

  describe('preview object URLs', () => {
    const video = (name: string) => new File(['v'], name, { type: 'video/mp4' });
    const revoked = () => (URL.revokeObjectURL as unknown as ReturnType<typeof vi.fn>).mock.calls.map((c) => c[0]);
    const preview = (name: string) =>
      document.querySelector(`img[alt="${name}"], video[aria-label="${name}"]`);
    const srcOf = (name: string) => preview(name)?.getAttribute('src') ?? null;

    function renderStrict() {
      return render(
        <StrictMode>
          <AnonWrapper><PartyPreSubmissionCard door={{ kind: 'party', token: 'tok' }} /></AnonWrapper>
        </StrictMode>,
      );
    }

    it('keeps earlier previews alive across picks and revokes only what is taken back, sent or left at unmount', async () => {
      let sentBody: unknown = null;
      installFetchMock({
        'GET /api/party/tok/presubmissions': () => jsonResponse({ open: true, max: 10, used: 0, remaining: 10 }),
        'POST /api/party/tok/presubmissions': (req) => {
          sentBody = req.body;
          return jsonResponse({ accepted: 2, rejected: 0, quotaRejected: 0, remaining: 8 });
        },
      });
      const { unmount } = renderStrict();
      const input = await screen.findByTestId('party-presubmit-input');

      // First pick: an image. Second pick: a video and another image.
      fireEvent.change(input, { target: { files: [photo('a.jpg')] } });
      await screen.findByAltText('a.jpg');
      const aSrc = srcOf('a.jpg');
      expect(aSrc).toMatch(/^blob:/);

      fireEvent.change(input, { target: { files: [video('b.mp4'), photo('c.jpg')] } });
      await screen.findByAltText('c.jpg');
      expect(preview('b.mp4')?.tagName).toBe('VIDEO');
      expect(srcOf('a.jpg')).toBe(aSrc);
      expect(revoked()).toEqual([]);
      const bSrc = srcOf('b.mp4');
      const cSrc = srcOf('c.jpg');

      // Taking back the video revokes that one URL only.
      fireEvent.click(screen.getByRole('button', { name: 'Togli b.mp4' }));
      await waitFor(() => expect(preview('b.mp4')).toBeNull());
      expect(revoked()).toEqual([bSrc]);
      expect(srcOf('a.jpg')).toBe(aSrc);
      expect(srcOf('c.jpg')).toBe(cSrc);

      // Sending revokes exactly the ones sent.
      fireEvent.click(screen.getByTestId('party-presubmit-send'));
      await waitFor(() => expect(screen.queryByTestId('party-presubmit-picks')).toBeNull());
      expect(sentBody).not.toBeNull();
      expect([...revoked()].sort()).toEqual([aSrc, bSrc, cSrc].sort());

      // A new pick after the send stays alive until the card goes away.
      fireEvent.change(input, { target: { files: [video('d.mp4')] } });
      await waitFor(() => expect(preview('d.mp4')?.tagName).toBe('VIDEO'));
      const dSrc = srcOf('d.mp4');
      expect(revoked()).not.toContain(dSrc);

      unmount();
      expect(revoked()).toContain(dSrc);
      // Each URL is revoked exactly once.
      expect(new Set(revoked()).size).toBe(revoked().length);
    });

    it('revokes every preview still shown when the card unmounts', async () => {
      installFetchMock({
        'GET /api/party/tok/presubmissions': () => jsonResponse({ open: true, max: 10, used: 0, remaining: 10 }),
      });
      const { unmount } = renderStrict();
      const input = await screen.findByTestId('party-presubmit-input');
      fireEvent.change(input, { target: { files: [photo('a.jpg')] } });
      fireEvent.change(input, { target: { files: [video('b.mp4')] } });
      await waitFor(() => expect(preview('b.mp4')?.tagName).toBe('VIDEO'));
      const shown = [srcOf('a.jpg'), srcOf('b.mp4')];
      expect(revoked()).toEqual([]);

      unmount();
      expect([...revoked()].sort()).toEqual([...shown].sort());
    });
  });
});
