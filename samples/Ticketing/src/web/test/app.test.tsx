import {
  type BffUserResponse,
  configureApi,
  createAppRouter,
  createBffAuth,
  createShellQueryClient,
  parseRuntimeConfig,
  rootRoute,
  routesOf,
  ShellProvider,
} from '@moderato-dev/shell';
import { tailwindComponents } from '@moderato-dev/ui-tailwind';
import { createMemoryHistory, RouterProvider } from '@tanstack/react-router';
import { render, screen, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { describe, expect, it, vi } from 'vitest';
import { server } from './setup.js';
import { features } from '../src/features.js';
import { createAppI18n } from '../src/i18n.js';
import { Layout } from '../src/Layout.js';

/** The real composition (shell, adapter, features, BFF client) against the MSW mock of the BFF. */
async function renderApp(path: string, language = 'en') {
  const config = parseRuntimeConfig({ apiBaseUrl: 'http://localhost', bffBaseUrl: 'http://localhost' });
  const assign = vi.fn();
  const auth = createBffAuth({ bffBaseUrl: config.bffBaseUrl, assign, currentLocation: () => path });
  configureApi({ baseUrl: config.apiBaseUrl, fetch: (request) => fetch(request) });
  const queryClient = createShellQueryClient();
  const router = createAppRouter(rootRoute.addChildren(routesOf(features)), queryClient, {
    history: createMemoryHistory({ initialEntries: [path] }),
  });
  render(
    <ShellProvider
      config={config}
      auth={auth}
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
  return { assign };
}

describe('The app', () => {
  it('signs the user in through the BFF and shows the start page in the layout', async () => {
    await renderApp('/');
    expect(await screen.findByRole('heading', { level: 1, name: 'Welcome to Ticketing' })).toBeInTheDocument();
    expect(screen.getByRole('navigation', { name: 'Main' })).toBeInTheDocument();
    expect(screen.getByText('Test User')).toBeInTheDocument();
  });

  it('speaks the user language', async () => {
    await renderApp('/', 'nl');
    expect(await screen.findByRole('heading', { level: 1, name: 'Welkom bij Ticketing' })).toBeInTheDocument();
  });

  it('signs out through the session-bound logout url', async () => {
    const { assign } = await renderApp('/');
    await userEvent.click(await screen.findByRole('button', { name: 'Sign out' }));
    expect(assign).toHaveBeenCalledWith('/bff/logout?sid=test&returnUrl=%2F');
  });

  it('shows an unknown address as not found, inside the layout', async () => {
    await renderApp('/nowhere');
    expect(await screen.findByText('Page not found')).toBeInTheDocument();
    expect(screen.getByRole('navigation', { name: 'Main' })).toBeInTheDocument();
  });
});

describe('The layout', () => {
  it('shows who is signed in and for which tenant', async () => {
    await renderApp('/');
    expect(await screen.findByText('Test User')).toBeInTheDocument();
    expect(screen.getByText('globex-live')).toBeInTheDocument();
  });

  it('lists the navigation entries the user may use, in the user language', async () => {
    await renderApp('/', 'nl');
    const navigation = await screen.findByRole('navigation', { name: 'Hoofdmenu' });
    expect(within(navigation).getByRole('link', { name: 'Voorstellingen' })).toBeInTheDocument();
    expect(within(navigation).getByRole('link', { name: 'Mijn bestellingen' })).toBeInTheDocument();
  });

  it('hides the back office from a buyer', async () => {
    await renderApp('/');
    const navigation = await screen.findByRole('navigation', { name: 'Main' });
    expect(within(navigation).getByRole('link', { name: 'Performances' })).toBeInTheDocument();
    expect(within(navigation).queryByRole('link', { name: 'Payments' })).not.toBeInTheDocument();
  });

  it('shows the back office to someone with its permissions', async () => {
    const alice: BffUserResponse = { sub: 'a', name: 'Alice', tenantId: 'acme-events', permissions: ['payments.read', 'catalog.halls.manage'], logoutUrl: '/bff/logout?sid=a' };
    server.use(http.get('*/bff/user', () => HttpResponse.json(alice)));
    await renderApp('/');
    const navigation = await screen.findByRole('navigation', { name: 'Main' });
    expect(within(navigation).getByRole('link', { name: 'Payments' })).toBeInTheDocument();
    expect(within(navigation).getByRole('link', { name: 'Halls' })).toBeInTheDocument();
  });
});
