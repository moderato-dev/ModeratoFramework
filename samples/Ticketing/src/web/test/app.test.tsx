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
import { createMemoryHistory, RouterProvider } from '@tanstack/react-router';
import { render, screen, waitFor, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { describe, expect, it, vi } from 'vitest';
import { server } from './setup.js';
import { features } from '../src/features.js';
import { createAppI18n } from '../src/i18n.js';
import { Layout } from '../src/Layout.js';

async function renderApp(path: string, language = 'en', unitPaths?: string[]) {
  const config = parseRuntimeConfig({
    apiBaseUrl: 'http://localhost',
    bffBaseUrl: 'http://localhost',
    ...(unitPaths ? { unitPaths } : {}),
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
    expect(await screen.findByRole('heading', { level: 1 })).toHaveTextContent(
      'Welcome to Ticketing',
    );
    expect(screen.getByTestId('navigation')).toHaveAccessibleName('Main');
    expect(screen.getByTestId('user-name')).toHaveTextContent('Test User');
  });

  it('shows the venue of the address in the header, to switch to another', async () => {
    window.history.pushState({}, '', '/v/city-theatre/');
    server.use(
      http.get('http://localhost/api/moderato/units/current', () =>
        HttpResponse.json({
          levels: [
            {
              unitType: 'venue',
              id: '0197a3a0-0000-7000-8000-0000000000e1',
              slug: 'city-theatre',
              name: 'City Theatre',
              isArchived: false,
              hasList: true,
            },
          ],
        }),
      ),
    );
    try {
      await renderApp('/', 'en', ['/v/{venue}']);

      await waitFor(() => {
        expect(screen.getByTestId('units')).toHaveTextContent('City Theatre');
      });
    } finally {
      window.history.pushState({}, '', '/');
    }
  });

  it('speaks the user language', async () => {
    await renderApp('/', 'nl');
    expect(await screen.findByRole('heading', { level: 1 })).toHaveTextContent(
      'Welkom bij Ticketing',
    );
  });

  it('signs out through the session-bound logout url', async () => {
    const { assign } = await renderApp('/');
    await userEvent.click(await screen.findByTestId('sign-out'));
    expect(assign).toHaveBeenCalledWith('/bff/logout?sid=test&returnUrl=%2F');
  });

  it('shows an unknown address as not found, inside the layout', async () => {
    await renderApp('/nowhere');
    expect(await screen.findByTestId('page-not-found')).toBeInTheDocument();
    expect(screen.getByTestId('navigation')).toBeInTheDocument();
  });
});

describe('A user without a tenant', () => {
  const visitor: BffUserResponse = {
    sub: 'n',
    name: 'Nora',
    isTenantMissing: true,
    permissions: [],
    logoutUrl: '/bff/logout?sid=n',
  };

  it('gets a page that says so', async () => {
    server.use(http.get('*/bff/user', () => HttpResponse.json(visitor)));
    await renderApp('/');

    expect(await screen.findByTestId('no-tenant')).toBeInTheDocument();
    expect(screen.queryByTestId('navigation')).not.toBeInTheDocument();
  });

  it('chooses a tenant at the start page as platform administrator', async () => {
    const acme = { tenantId: 't-1', slug: 'acme-events', name: 'Acme Events', isSuspended: false };
    server.use(
      http.get('*/bff/user', () =>
        HttpResponse.json({ ...visitor, permissions: ['tenants.read', 'tenants.users.read'] }),
      ),
      http.all('*/api/moderato/tenants', () =>
        HttpResponse.json({ items: [acme], page: 1, pageSize: 20, totalCount: 1 }),
      ),
    );
    await renderApp('/');

    expect(await screen.findByTestId('tenant-acme-events')).toHaveTextContent('Acme Events');
    expect(await screen.findByTestId('tenant-switcher')).toBeInTheDocument();
    expect(screen.getByTestId('nav-tenants')).toHaveTextContent('Organisations');
  });
});

describe('The settings', () => {
  it('has a place for the platform and one for the organisation, each for its own admin', async () => {
    const petra: BffUserResponse = {
      sub: 'p',
      name: 'Petra',
      permissions: ['reservations.settings.manage-platform'],
      logoutUrl: '/bff/logout?sid=p',
    };
    server.use(http.get('*/bff/user', () => HttpResponse.json(petra)));
    await renderApp('/platform-settings', 'nl');

    expect(await screen.findByTestId('settings-orders')).toHaveTextContent('Bestellingen');
    expect(screen.getByTestId('nav-platform-settings')).toHaveTextContent('Platforminstellingen');
    expect(screen.queryByTestId('nav-settings')).not.toBeInTheDocument();
  });
});

describe('The admin area', () => {
  it('lists the screens the admin may open, and no others', async () => {
    const tessa: BffUserResponse = {
      sub: 't',
      name: 'Tessa',
      permissions: ['identity.users.read', 'tenants.profile.read'],
      logoutUrl: '/bff/logout?sid=t',
    };
    server.use(http.get('*/bff/user', () => HttpResponse.json(tessa)));
    await renderApp('/admin', 'nl');

    expect(await screen.findByTestId('admin-users')).toHaveTextContent('Gebruikers');
    expect(screen.getByTestId('admin-settings')).toHaveTextContent('Instellingen');
    expect(screen.getByTestId('admin-settings')).toHaveTextContent('Naam, contact en bestellingen');
    expect(screen.getByTestId('admin-settings-open')).toHaveAttribute('href', '/settings');
    expect(screen.queryByTestId('admin-roles')).not.toBeInTheDocument();
    expect(screen.getByTestId('nav-admin')).toHaveTextContent('Beheer');
  });
});

describe('The audit log', () => {
  it('tells what happened with the texts of the modules', async () => {
    const placed = {
      recordId: 'r-1',
      scopeId: 's-1',
      scopeKey: 'audit.orders.placed',
      scopeParameters: { seats: { kind: 'wholeNumber', value: '2' } },
      category: 'change',
      userId: 'user-1',
      userName: 'Test User',
      occurredAt: '2026-12-10T09:00:00Z',
      module: 'reservations',
      entityType: 'order',
      entityId: '12',
      action: 'created',
      changes: [],
      extensions: {},
    };
    server.use(
      http.get('*/api/moderato/audit/access', () =>
        HttpResponse.json({ modules: ['reservations'], hasUnits: false, hasUserNames: false }),
      ),
      http.all('*/api/moderato/audit/records', () =>
        HttpResponse.json({ items: [placed], page: 1, pageSize: 25, totalItems: 1, totalPages: 1 }),
      ),
    );
    await renderApp('/audit', 'nl');

    const records = await screen.findByTestId('audit-records');
    expect(records).toHaveTextContent('Bestelling geplaatst voor 2 stoelen');
    expect(records).toHaveTextContent('Bestelling 12');
    expect(await screen.findByTestId('nav-audit')).toHaveTextContent('Auditlog');
  });
});

describe('The layout', () => {
  it('shows who is signed in and for which tenant', async () => {
    await renderApp('/');
    expect(await screen.findByTestId('user-name')).toHaveTextContent('Test User');
    expect(screen.getByTestId('user-tenant')).toHaveTextContent('globex-live');
  });

  it('lists the navigation entries the user may use, in the user language', async () => {
    await renderApp('/', 'nl');
    const navigation = await screen.findByTestId('navigation');
    expect(navigation).toHaveAccessibleName('Hoofdmenu');
    expect(within(navigation).getByTestId('nav-catalog')).toHaveTextContent('Voorstellingen');
    expect(within(navigation).getByTestId('nav-booking-orders')).toHaveTextContent(
      'Mijn bestellingen',
    );
  });

  it('hides the back office from a buyer', async () => {
    await renderApp('/');
    const navigation = await screen.findByTestId('navigation');
    expect(within(navigation).getByTestId('nav-catalog')).toBeInTheDocument();
    expect(within(navigation).queryByTestId('nav-backoffice-payments')).not.toBeInTheDocument();
  });

  it('shows the back office to someone with its permissions', async () => {
    const alice: BffUserResponse = {
      sub: 'a',
      name: 'Alice',
      tenantId: '0193f000-0000-7000-8000-000000000001',
      tenantSlug: 'acme-events',
      permissions: ['payments.read', 'catalog.halls.manage'],
      logoutUrl: '/bff/logout?sid=a',
    };
    server.use(http.get('*/bff/user', () => HttpResponse.json(alice)));
    await renderApp('/');
    const navigation = await screen.findByTestId('navigation');
    expect(within(navigation).getByTestId('nav-backoffice-payments')).toBeInTheDocument();
    expect(within(navigation).getByTestId('nav-backoffice-halls')).toBeInTheDocument();
  });
});
