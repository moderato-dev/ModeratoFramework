import {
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
import { describe, expect, it, vi } from 'vitest';
import { createAppI18n } from '../src/i18n.js';
import { Layout } from '../src/Layout.js';
import { features } from '../src/router.js';

/** The real composition (shell, adapter, feature, BFF client) against the MSW mock. */
async function renderApp(path: string, language = 'en') {
  const config = parseRuntimeConfig({
    apiBaseUrl: 'http://localhost',
    bffBaseUrl: 'http://localhost',
  });
  const assign = vi.fn();
  const auth = createBffAuth({
    bffBaseUrl: config.bffBaseUrl,
    assign,
    currentLocation: () => path,
  });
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
  return { router, assign };
}

describe('The playground app', () => {
  it('signs the user in through the BFF and shows the navigation they may use', async () => {
    await renderApp('/demo');
    const nav = await screen.findByTestId('navigation');
    expect(within(nav).getByTestId('nav-demo')).toHaveAttribute('href', '/demo');
    expect(screen.getByTestId('user-name')).toHaveTextContent('Demo User');
  });

  it('pages through the demo items with the page in the URL', async () => {
    const { router } = await renderApp('/demo');
    expect(await screen.findByTestId('item-count')).toHaveTextContent('42 items');
    await userEvent.click(screen.getByTestId('pagination-next'));
    expect(await screen.findByRole('rowheader', { name: 'Demo item 26' })).toBeInTheDocument();
    expect(router.state.location.search).toMatchObject({ page: 2 });
  });

  it('speaks the user language', async () => {
    await renderApp('/demo', 'nl');
    expect(await screen.findByTestId('item-count')).toHaveTextContent('42 items');
    expect(screen.getByTestId('demo-search')).toHaveAccessibleName('Zoeken');
  });

  it('switches between the system, light and dark colour scheme from the layout', async () => {
    await renderApp('/demo');
    await userEvent.selectOptions(await screen.findByTestId('color-scheme'), 'dark');
    expect(document.documentElement.dataset.colorScheme).toBe('dark');
    await userEvent.selectOptions(screen.getByTestId('color-scheme'), 'system');
    expect(document.documentElement.dataset.colorScheme).toBeUndefined();
  });

  it('signs out through the session-bound logout url', async () => {
    const { assign } = await renderApp('/demo');
    await userEvent.click(await screen.findByTestId('sign-out'));
    expect(assign).toHaveBeenCalledWith('/bff/logout?sid=demo&returnUrl=%2F');
  });

  it('shows an item the API does not know (404) as not found, inside the layout', async () => {
    await renderApp('/demo/00000000-0000-4000-8000-999999999999');
    expect(await screen.findByTestId('page-not-found')).toBeInTheDocument();
    expect(screen.getByTestId('navigation')).toBeInTheDocument();
  });
});
