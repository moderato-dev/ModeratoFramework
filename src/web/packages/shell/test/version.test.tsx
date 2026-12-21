import type { UiComponents } from '@moderato-dev/ui-contracts';
import { render, screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import type { ReactNode } from 'react';
import { describe, expect, it, vi } from 'vitest';
import { createShellQueryClient, parseRuntimeConfig, ShellProvider } from '../src/index.js';
import { appVersionHeader, createAppVersionWatch, withAppVersion } from '../src/version.js';
import { testComponents } from './ui.js';

const components = {
  ...testComponents,
  Text: ({ children }: { children: ReactNode }) => <p>{children}</p>,
  Alert: ({
    title,
    children,
    actions,
  }: {
    title?: string;
    children: ReactNode;
    actions?: ReactNode;
  }) => (
    <div role="status">
      <strong>{title}</strong>
      {children}
      {actions}
    </div>
  ),
  ToastProvider: ({ children }: { children: ReactNode }) => children,
} as unknown as UiComponents;

const answeredBy = (version?: string) =>
  new Response(null, { status: 204, headers: version ? { [appVersionHeader]: version } : {} });

describe('The app version watch', () => {
  it('reports a new version when the API answers with another version than the frontend was built with', () => {
    const watch = createAppVersionWatch('2026.3.0');

    watch.observe(answeredBy('2026.3.1'));

    expect(watch.isNewVersionAvailable()).toBe(true);
  });

  it('stays quiet while the API runs the version the frontend was built with', () => {
    const watch = createAppVersionWatch('2026.3.0');

    watch.observe(answeredBy('2026.3.0'));

    expect(watch.isNewVersionAvailable()).toBe(false);
  });

  it('never compares in a build without a version (a local build)', () => {
    const watch = createAppVersionWatch(undefined);

    watch.observe(answeredBy('2026.3.1'));

    expect(watch.isNewVersionAvailable()).toBe(false);
  });

  it('ignores a response without the version header', () => {
    const watch = createAppVersionWatch('2026.3.0');

    watch.observe(answeredBy());

    expect(watch.isNewVersionAvailable()).toBe(false);
  });

  it('tells its listeners once, on the first mismatch', () => {
    const watch = createAppVersionWatch('2026.3.0');
    const listener = vi.fn();
    watch.subscribe(listener);

    watch.observe(answeredBy('2026.3.1'));
    watch.observe(answeredBy('2026.3.1'));

    expect(listener).toHaveBeenCalledTimes(1);
  });

  it('reads the header of every response the API client fetches', async () => {
    const watch = createAppVersionWatch('2026.3.0');
    const fetch = withAppVersion(watch, () => Promise.resolve(answeredBy('2026.3.1')));

    await fetch(new Request('https://api.example/ping'));

    expect(watch.isNewVersionAvailable()).toBe(true);
  });
});

describe('The new version banner', () => {
  const renderShell = (watch: ReturnType<typeof createAppVersionWatch>, refreshApp: () => void) =>
    render(
      <ShellProvider
        config={parseRuntimeConfig({ apiBaseUrl: '/api' })}
        auth={false}
        queryClient={createShellQueryClient()}
        components={components}
        navigate={() => undefined}
        versionWatch={watch}
        refreshApp={refreshApp}
      >
        <p>page</p>
      </ShellProvider>,
    );

  it('is not shown while the versions match', () => {
    renderShell(createAppVersionWatch('2026.3.0'), vi.fn());

    expect(screen.queryByText('A new version is available')).toBeNull();
  });

  it('appears on a mismatch without replacing the page, and refreshes the app on request', async () => {
    const watch = createAppVersionWatch('2026.3.0');
    const refreshApp = vi.fn();
    renderShell(watch, refreshApp);

    watch.observe(answeredBy('2026.3.1'));
    await userEvent.click(await screen.findByRole('button', { name: 'Refresh' }));

    expect(screen.getByText('A new version is available')).toBeTruthy();
    expect(screen.getByText('page')).toBeTruthy();
    expect(refreshApp).toHaveBeenCalledTimes(1);
  });
});
