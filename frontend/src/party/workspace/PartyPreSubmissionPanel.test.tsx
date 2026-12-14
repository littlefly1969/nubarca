import { afterEach, describe, expect, it, vi } from 'vitest';
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { AuthedWrapper, installFetchMock, jsonResponse } from '../../test-utils';
import { PartyPreSubmissionPanel } from './PartyPreSubmissionPanel';
import { CREW_CAPABILITIES } from '../crew/crewModel';
import { crewPartyApi, PartyApiProvider } from './partyApi';

/**
 * The host's side of "media sent before the party": the budget per guest and
 * what the slideshow plays. Each decision saves only itself; a collaborator
 * the server refuses sees no panel at all.
 */
afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

const URL_ = '/api/albums/a1/party-presubmission-settings';
const settings = { maxPerGuest: 3, slideshowSource: 'mixed', sectionId: null, approvedCount: 4, pendingCount: 2 };

describe('PartyPreSubmissionPanel', () => {
  it('saves only the budget', async () => {
    const mock = installFetchMock({
      [`GET ${URL_}`]: () => jsonResponse(settings),
      [`PATCH ${URL_}`]: () => jsonResponse({ ...settings, maxPerGuest: 10 }),
    });
    render(<AuthedWrapper><PartyPreSubmissionPanel albumId="a1" show="budget" /></AuthedWrapper>);
    const input = await screen.findByTestId('party-presubmit-max');
    fireEvent.change(input, { target: { value: '10' } });
    fireEvent.click(screen.getByTestId('party-presubmit-save'));
    await waitFor(() => {
      const patch = mock.calls.find((c) => c.method === 'PATCH');
      expect(patch && JSON.parse(patch.body!)).toEqual({ maxPerGuest: 10 });
    });
  });

  it('refuses a budget over the limit without calling the server', async () => {
    const mock = installFetchMock({ [`GET ${URL_}`]: () => jsonResponse(settings) });
    render(<AuthedWrapper><PartyPreSubmissionPanel albumId="a1" show="budget" /></AuthedWrapper>);
    fireEvent.change(await screen.findByTestId('party-presubmit-max'), { target: { value: '99' } });
    fireEvent.click(screen.getByTestId('party-presubmit-save'));
    await new Promise((r) => setTimeout(r, 20));
    expect(mock.calls.some((c) => c.method === 'PATCH')).toBe(false);
  });

  it('switches the slideshow source on its own', async () => {
    const mock = installFetchMock({
      [`GET ${URL_}`]: () => jsonResponse(settings),
      [`PATCH ${URL_}`]: () => jsonResponse({ ...settings, slideshowSource: 'presubmitted' }),
    });
    render(<AuthedWrapper><PartyPreSubmissionPanel albumId="a1" show="slideshow" /></AuthedWrapper>);
    const card = await screen.findByTestId('party-presubmit-source-presubmitted');
    fireEvent.click(card.querySelector('input') ?? card);
    await waitFor(() => {
      const patch = mock.calls.find((c) => c.method === 'PATCH');
      expect(patch && JSON.parse(patch.body!)).toEqual({ slideshowSource: 'presubmitted' });
    });
  });

  it('stays away when the server refuses the settings', async () => {
    installFetchMock({ [`GET ${URL_}`]: () => jsonResponse({ error: 'forbidden' }, 403) });
    const { container } = render(<AuthedWrapper><PartyPreSubmissionPanel albumId="a1" show="budget" /></AuthedWrapper>);
    await new Promise((r) => setTimeout(r, 20));
    expect(container.querySelector('[data-testid="party-presubmit-budget"]')).toBeNull();
  });

  it('lets the delegated regia choose the source on its own route, and hides the budget from it', async () => {
    const crewUrl = '/api/party-crew/parties/p1/presubmission-settings';
    const mock = installFetchMock({
      [`GET ${crewUrl}`]: () => jsonResponse(settings),
      [`PATCH ${crewUrl}`]: () => jsonResponse({ ...settings, slideshowSource: 'live' }),
    });
    const director = crewPartyApi('p1', [CREW_CAPABILITIES.screensManage]);
    const { container } = render(
      <AuthedWrapper>
        <PartyApiProvider api={director}>
          <PartyPreSubmissionPanel albumId="a1" show="budget" />
          <PartyPreSubmissionPanel albumId="a1" show="slideshow" />
        </PartyApiProvider>
      </AuthedWrapper>,
    );
    const card = await screen.findByTestId('party-presubmit-source-live');
    expect(container.querySelector('[data-testid="party-presubmit-budget"]')).toBeNull();
    fireEvent.click(card.querySelector('input') ?? card);
    await waitFor(() => {
      const patch = mock.calls.find((c) => c.method === 'PATCH');
      expect(patch?.url).toBe(crewUrl);
      expect(JSON.parse(patch!.body!)).toEqual({ slideshowSource: 'live' });
    });
    expect(mock.calls.some((c) => c.url.includes('/api/albums/'))).toBe(false);
  });
});
