import type { UiComponents } from '@moderato-dev/ui-contracts';
import { act, render, screen } from '@testing-library/react';
import type { ReactNode } from 'react';
import { afterEach, describe, expect, it } from 'vitest';
import {
  appEnvironmentHeader,
  createEnvironmentWatch,
  createShellQueryClient,
  environmentBannerOf,
  parseRuntimeConfig,
  RuntimeConfigError,
  ShellProvider,
  withEnvironment,
  type EnvironmentBannerOptions,
  type EnvironmentWatch,
} from '../src/index.js';
import { testComponents } from './ui.js';

const components = {
  ...testComponents,
  Alert: ({ title, children, tone }: { title?: string; children: ReactNode; tone: string }) => (
    <div role="status" data-tone={tone}>
      <strong>{title}</strong>
      {children}
    </div>
  ),
  ToastProvider: ({ children }: { children: ReactNode }) => children,
} as unknown as UiComponents;

const answeredFrom = (environment?: string) =>
  new Response(null, {
    status: 204,
    headers: environment ? { [appEnvironmentHeader]: environment } : {},
  });

describe('The environment in config.json', () => {
  it('is optional', () => {
    expect(parseRuntimeConfig({ apiBaseUrl: '/' }).environment).toBeUndefined();
  });

  it('carries the name and what the host configured', () => {
    const config = parseRuntimeConfig({
      apiBaseUrl: '/',
      environment: { name: 'Acceptance', label: 'ACC', tone: 'danger', isBannerShown: true },
    });

    expect(config.environment).toEqual({
      name: 'Acceptance',
      label: 'ACC',
      tone: 'danger',
      isBannerShown: true,
    });
  });

  it('refuses an environment without a name or with an unknown tone', () => {
    expect(() => parseRuntimeConfig({ apiBaseUrl: '/', environment: { tone: 'pink' } })).toThrow(
      RuntimeConfigError,
    );
  });
});

describe('The environment banner rule', () => {
  it('shows every environment but Production, with a short label and a tone', () => {
    expect(environmentBannerOf({ name: 'Acceptance' })).toEqual({
      name: 'Acceptance',
      label: 'ACC',
      tone: 'warning',
    });
    expect(environmentBannerOf({ name: 'Development' })).toEqual({
      name: 'Development',
      label: 'DEV',
      tone: 'info',
    });
    expect(environmentBannerOf({ name: 'Production' })).toBeNull();
    expect(environmentBannerOf(undefined)).toBeNull();
  });

  it("takes the app's labels, tones and hidden environments", () => {
    const options: EnvironmentBannerOptions = {
      hiddenIn: ['Production', 'Demo'],
      labels: { Acceptance: 'UAT' },
      tones: { Acceptance: 'danger' },
    };

    expect(environmentBannerOf({ name: 'Acceptance' }, options)).toEqual({
      name: 'Acceptance',
      label: 'UAT',
      tone: 'danger',
    });
    expect(environmentBannerOf({ name: 'Demo' }, options)).toBeNull();
  });

  it("lets the host's configuration win over the app's, and the app switch it off", () => {
    expect(
      environmentBannerOf(
        { name: 'Production', label: 'PRD', tone: 'danger', isBannerShown: true },
        { labels: { Production: 'LIVE' } },
      ),
    ).toEqual({ name: 'Production', label: 'PRD', tone: 'danger' });
    expect(environmentBannerOf({ name: 'Acceptance', isBannerShown: false })).toBeNull();
    expect(environmentBannerOf({ name: 'Acceptance' }, false)).toBeNull();
  });
});

describe('The environment watch', () => {
  it('reads the header when config.json names no environment (a web app hosted apart)', async () => {
    const watch = createEnvironmentWatch(undefined);
    const fetch = withEnvironment(watch, () => Promise.resolve(answeredFrom('Acceptance')));

    await fetch(new Request('https://api.example/ping'));

    expect(watch.current()).toEqual({ name: 'Acceptance' });
  });

  it('keeps the environment of config.json over the header', () => {
    const watch = createEnvironmentWatch({ name: 'Test', label: 'T' });

    watch.observe(answeredFrom('Acceptance'));

    expect(watch.current()).toEqual({ name: 'Test', label: 'T' });
  });
});

describe('The environment banner', () => {
  afterEach(() => {
    document.title = '';
  });

  const renderShell = (
    environment: unknown,
    options?: EnvironmentBannerOptions | false,
    watch?: EnvironmentWatch,
  ) =>
    render(
      <ShellProvider
        config={parseRuntimeConfig({ apiBaseUrl: '/api', environment })}
        auth={false}
        queryClient={createShellQueryClient()}
        components={components}
        navigate={() => undefined}
        {...(options === undefined ? {} : { environmentBanner: options })}
        {...(watch ? { environmentWatch: watch } : {})}
      >
        <p>page</p>
      </ShellProvider>,
    );

  it('names the environment above the page and prefixes the document title', async () => {
    document.title = 'Ticketing';

    renderShell({ name: 'Acceptance' });

    const banner = await screen.findByRole('status');
    expect(banner.textContent).toContain('ACC');
    expect(banner.textContent).toContain('Environment: Acceptance');
    expect(banner.dataset['tone']).toBe('warning');
    expect(screen.getByText('page')).toBeTruthy();
    expect(document.title).toBe('[ACC] Ticketing');
  });

  it('keeps the prefix when a page changes the title', async () => {
    renderShell({ name: 'Acceptance' });

    await act(async () => {
      document.title = 'Orders';
      await new Promise((resolve) => setTimeout(resolve, 0));
    });

    expect(document.title).toBe('[ACC] Orders');
  });

  it('is not shown in Production, nor when the app switches it off', () => {
    document.title = 'Ticketing';
    const { unmount } = renderShell({ name: 'Production' });
    expect(screen.queryByRole('status')).toBeNull();
    unmount();

    renderShell({ name: 'Acceptance' }, false);

    expect(screen.queryByRole('status')).toBeNull();
    expect(document.title).toBe('Ticketing');
  });

  it('appears once an API response names the environment', async () => {
    const watch = createEnvironmentWatch(undefined);
    renderShell(undefined, undefined, watch);
    expect(screen.queryByRole('status')).toBeNull();

    act(() => {
      watch.observe(answeredFrom('Test'));
    });

    expect((await screen.findByRole('status')).textContent).toContain('Environment: Test');
  });
});
