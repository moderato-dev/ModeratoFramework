import { createMemoryHistory, createRoute, RouterProvider } from '@tanstack/react-router';
import { render, screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { afterEach, describe, expect, it, vi } from 'vitest';
import {
  createAppRouter,
  createShellQueryClient,
  lazyPage,
  loadFile,
  parseRuntimeConfig,
  rootRoute,
  ShellProvider,
} from '../src/index.js';
import { createAppVersionWatch } from '../src/version.js';

type Page = { ReportsPage: () => React.ReactNode };

const page: Page = { ReportsPage: () => <p data-testid="reports">Reports</p> };
const online = () => Promise.resolve(new Response('Healthy'));
const offline = () => Promise.reject(new TypeError('Failed to fetch'));

function open(
  load: () => Promise<Page>,
  request: () => Promise<Response> = online,
  loader: () => Promise<unknown> = () => Promise.resolve(),
) {
  const refreshApp = vi.fn();
  const queryClient = createShellQueryClient();
  const router = createAppRouter(
    rootRoute.addChildren([
      createRoute({
        getParentRoute: () => rootRoute,
        path: 'reports',
        loader,
        component: lazyPage(load, 'ReportsPage'),
      }),
    ]),
    queryClient,
    { history: createMemoryHistory({ initialEntries: ['/reports'] }) },
  );
  render(
    <ShellProvider
      config={parseRuntimeConfig({ apiBaseUrl: '/api' })}
      auth={false}
      queryClient={queryClient}
      navigate={vi.fn()}
      versionWatch={createAppVersionWatch('2026.3.0', { request })}
      refreshApp={refreshApp}
      telemetry={vi.fn()}
    >
      <RouterProvider router={router} />
    </ShellProvider>,
  );
  return { refreshApp };
}

describe('A lazy page', () => {
  afterEach(() => {
    sessionStorage.clear();
    vi.restoreAllMocks();
  });

  it('shows the page', async () => {
    open(() => Promise.resolve(page));

    expect(await screen.findByTestId('reports')).toBeInTheDocument();
  });

  it.each([
    'Failed to fetch dynamically imported module: https://app/assets/ReportsPage-a1.js',
    'error loading dynamically imported module: https://app/assets/ReportsPage-a1.js',
    'Importing a module script failed.',
    'Unable to preload CSS for /assets/ReportsPage-a1.css',
  ])('offers the new version when its file is gone after a deploy: %s', async (message) => {
    vi.spyOn(console, 'error').mockImplementation(() => undefined);
    const { refreshApp } = open(() => Promise.reject(new TypeError(message)));

    expect(await screen.findByTestId('problem-refresh')).toBeInTheDocument();
    const problem = screen.getByTestId('problem');
    expect(problem).toHaveTextContent('A new version is available');
    expect(problem).not.toHaveTextContent('Something went wrong');
    // TanStack Router reloads by itself and notes it here.
    expect(sessionStorage).toHaveLength(0);
    expect(refreshApp).not.toHaveBeenCalled();

    await userEvent.click(screen.getByTestId('problem-refresh'));
    expect(refreshApp).toHaveBeenCalledTimes(1);
  });

  it('names the connection when the server cannot be reached, and loads the page on a retry', async () => {
    vi.spyOn(console, 'error').mockImplementation(() => undefined);
    const load = vi
      .fn<() => Promise<Page>>()
      .mockRejectedValueOnce(new TypeError('Failed to fetch dynamically imported module: x'))
      .mockResolvedValue(page);
    open(load, offline);

    await userEvent.click(await screen.findByTestId('problem-retry'));

    expect(await screen.findByTestId('reports')).toBeInTheDocument();
  });

  it('offers the new version when a file of its loader is gone after a deploy', async () => {
    vi.spyOn(console, 'error').mockImplementation(() => undefined);
    open(
      () => Promise.resolve(page),
      online,
      () =>
        loadFile(() =>
          Promise.reject(new TypeError('Failed to fetch dynamically imported module: queries.js')),
        ),
    );

    expect(await screen.findByTestId('problem-refresh')).toBeInTheDocument();
  });

  it('keeps the general error for a page that breaks while it loads', async () => {
    vi.spyOn(console, 'error').mockImplementation(() => undefined);
    open(() => Promise.reject(new Error('x is not a function')));

    expect(await screen.findByTestId('problem')).toHaveTextContent('Something went wrong');
    expect(screen.queryByTestId('problem-refresh')).not.toBeInTheDocument();
  });
});
