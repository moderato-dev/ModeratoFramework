import { render, screen } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { createShellQueryClient, parseRuntimeConfig, ShellProvider } from '../src/index.js';
import {
  appVersionHeader,
  createAppVersionWatch,
  fetchAppVersion,
  type AppVersionWatch,
} from '../src/version.js';

const answeredBy = (version: string) =>
  new Response('Healthy', { headers: { [appVersionHeader]: version } });

let visibility: DocumentVisibilityState = 'visible';
const show = (state: DocumentVisibilityState) => {
  visibility = state;
  document.dispatchEvent(new Event('visibilitychange'));
};

function renderShell(versionWatch: AppVersionWatch) {
  return render(
    <ShellProvider
      config={parseRuntimeConfig({ apiBaseUrl: '/api' })}
      auth={false}
      queryClient={createShellQueryClient()}
      navigate={() => undefined}
      versionWatch={versionWatch}
    >
      <p>page</p>
    </ShellProvider>,
  );
}

describe('The version check of an open tab', () => {
  beforeEach(() => {
    visibility = 'visible';
    vi.spyOn(document, 'visibilityState', 'get').mockImplementation(() => visibility);
  });
  afterEach(() => {
    vi.useRealTimers();
    vi.restoreAllMocks();
  });

  it('asks the server once when the user comes back to the tab, and reports a new version', async () => {
    const request = vi.fn(() => Promise.resolve(answeredBy('2026.3.1')));
    renderShell(createAppVersionWatch('2026.3.0', { request }));
    expect(request).not.toHaveBeenCalled();

    show('hidden');
    show('visible');

    expect(await screen.findByTestId('new-version')).toBeInTheDocument();
    expect(request).toHaveBeenCalledTimes(1);
  });

  it('asks no more once it knows of a new version', async () => {
    const request = vi.fn(() => Promise.resolve(answeredBy('2026.3.1')));
    renderShell(createAppVersionWatch('2026.3.0', { request }));
    show('visible');
    await screen.findByTestId('new-version');

    show('visible');

    expect(request).toHaveBeenCalledTimes(1);
  });

  it('does nothing in a local build', async () => {
    const request = vi.fn(() => Promise.resolve(answeredBy('2026.3.1')));
    const watch = createAppVersionWatch(undefined, { request, checkIntervalMinutes: 1 });
    vi.useFakeTimers();
    renderShell(watch);

    show('visible');
    await vi.advanceTimersByTimeAsync(120_000);
    await watch.check();

    expect(request).not.toHaveBeenCalled();
  });

  it('has no fixed interval unless the app sets one', async () => {
    vi.useFakeTimers();
    const request = vi.fn(() => Promise.resolve(answeredBy('2026.3.0')));
    renderShell(createAppVersionWatch('2026.3.0', { request }));

    await vi.advanceTimersByTimeAsync(24 * 60 * 60_000);

    expect(request).not.toHaveBeenCalled();
  });

  it('asks at the interval the app sets, only while the tab is visible and the app is shown', async () => {
    vi.useFakeTimers();
    const request = vi.fn(() => Promise.resolve(answeredBy('2026.3.0')));
    const { unmount } = renderShell(
      createAppVersionWatch('2026.3.0', { request, checkIntervalMinutes: 15 }),
    );

    await vi.advanceTimersByTimeAsync(30 * 60_000);
    expect(request).toHaveBeenCalledTimes(2);

    show('hidden');
    await vi.advanceTimersByTimeAsync(30 * 60_000);
    expect(request).toHaveBeenCalledTimes(2);

    unmount();
    show('visible');
    await vi.advanceTimersByTimeAsync(30 * 60_000);
    expect(request).toHaveBeenCalledTimes(2);
  });

  it('tells whether the server answered: offline is not a new version', async () => {
    const watch = createAppVersionWatch('2026.3.0', {
      request: () => Promise.reject(new TypeError('Failed to fetch')),
    });

    expect(await watch.check()).toBe(false);
    expect(watch.isNewVersionAvailable()).toBe(false);
  });

  it.each([
    ['/', '/health/live'],
    ['https://api.example/', 'https://api.example/health/live'],
  ])(
    'is one small request without cookies, so it never keeps a session alive (%s)',
    async (apiBaseUrl, url) => {
      const fetch = vi.spyOn(globalThis, 'fetch').mockResolvedValue(answeredBy('2026.3.0'));

      await fetchAppVersion(apiBaseUrl);

      expect(fetch).toHaveBeenCalledExactlyOnceWith(
        url,
        expect.objectContaining({ credentials: 'omit', cache: 'no-store' }),
      );
    },
  );
});
