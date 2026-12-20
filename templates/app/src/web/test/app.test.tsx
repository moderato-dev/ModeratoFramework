import {
  configureApi,
  createAppRouter,
  //#if (signIn)
  createBffAuth,
  //#endif
  createShellQueryClient,
  parseRuntimeConfig,
  rootRoute,
  routesOf,
  ShellProvider,
} from '@moderato-dev/shell';
import { tailwindComponents } from '@moderato-dev/ui-tailwind';
import { createMemoryHistory, RouterProvider } from '@tanstack/react-router';
import { render, screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
//#if (signIn)
import { describe, expect, it, vi } from 'vitest';
//#else
import { afterEach, describe, expect, it, vi } from 'vitest';
//#endif
import { features } from '../src/features.js';
import { createAppI18n, supportedLanguages } from '../src/i18n.js';
import { Layout } from '../src/Layout.js';

//#if (signIn)
/** The real composition (shell, adapter, features, BFF client) against the MSW mock of the BFF. */
async function renderApp(path: string, language = 'en') {
  const config = parseRuntimeConfig({ apiBaseUrl: 'http://localhost', bffBaseUrl: 'http://localhost' });
  const assign = vi.fn();
  const auth = createBffAuth({ bffBaseUrl: config.bffBaseUrl, assign, currentLocation: () => path });
//#else
/** The real composition (shell, adapter, features) without sign-in (--auth none): no BFF client, no user. */
async function renderApp(path: string, language = 'en') {
  const config = parseRuntimeConfig({ apiBaseUrl: 'http://localhost' });
//#endif
  configureApi({ baseUrl: config.apiBaseUrl, fetch: (request) => fetch(request) });
  const queryClient = createShellQueryClient();
  const router = createAppRouter(rootRoute.addChildren(routesOf(features)), queryClient, {
    history: createMemoryHistory({ initialEntries: [path] }),
  });
  render(
    <ShellProvider
      config={config}
      //#if (signIn)
      auth={auth}
      //#else
      auth={false}
      //#endif
      queryClient={queryClient}
      components={tailwindComponents}
      navigate={(to) => void router.navigate({ to })}
      layout={Layout}
      i18n={await createAppI18n(language)}
      telemetry={vi.fn()}
    >
      <RouterProvider router={router} />
    </ShellProvider>,
  );
  //#if (signIn)
  return { assign };
  //#endif
}

describe('The app', () => {
  //#if (signIn)
  it('signs the user in through the BFF and shows the start page in the layout', async () => {
    await renderApp('/');
    expect(await screen.findByRole('heading', { level: 1, name: 'Welcome' })).toBeInTheDocument();
    expect(screen.getByRole('navigation', { name: 'Main' })).toBeInTheDocument();
    expect(screen.getByText('Test User')).toBeInTheDocument();
  });
  //#else
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('shows the start page in the layout without calling the BFF and without a user menu', async () => {
    const fetchSpy = vi.spyOn(globalThis, 'fetch');
    await renderApp('/');
    expect(await screen.findByRole('heading', { level: 1, name: 'Welcome' })).toBeInTheDocument();
    expect(screen.getByRole('navigation', { name: 'Main' })).toBeInTheDocument();
    expect(fetchSpy).not.toHaveBeenCalled();
    expect(screen.queryByRole('button', { name: 'Sign out' })).not.toBeInTheDocument();
  });
  //#endif

  const [, extra = ''] = supportedLanguages;
  it.skipIf(extra === '')('speaks the user language (the first extra language of languages.json)', async () => {
    const { default: messages } = (await import(`../src/locales/${extra}.json`)) as { default: { 'home.title': string } };
    await renderApp('/', extra);
    expect(await screen.findByRole('heading', { level: 1, name: messages['home.title'] })).toBeInTheDocument();
  });

  it('switches between the system, light and dark colour scheme from the layout', async () => {
    await renderApp('/');
    await userEvent.selectOptions(await screen.findByRole('combobox', { name: 'Colour scheme' }), 'Dark');
    expect(document.documentElement.dataset.colorScheme).toBe('dark');
    await userEvent.selectOptions(screen.getByRole('combobox', { name: 'Colour scheme' }), 'System');
    expect(document.documentElement.dataset.colorScheme).toBeUndefined();
  });

  //#if (signIn)
  it('signs out through the session-bound logout url', async () => {
    const { assign } = await renderApp('/');
    await userEvent.click(await screen.findByRole('button', { name: 'Sign out' }));
    expect(assign).toHaveBeenCalledWith('/bff/logout?sid=test&returnUrl=%2F');
  });
  //#endif

  it('shows an unknown address as not found, inside the layout', async () => {
    await renderApp('/nowhere');
    expect(await screen.findByText('Page not found')).toBeInTheDocument();
    expect(screen.getByRole('navigation', { name: 'Main' })).toBeInTheDocument();
  });
});
