import { createBrowserHistory, createRoute } from '@tanstack/react-router';
import { render, screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import {
  configureApi,
  createAppRouter,
  createShellQueryClient,
  parseRuntimeConfig,
  rootRoute,
  ShellProvider,
  UnitBreadcrumb,
} from '../src/index.js';
import { arriveInUnit, startPageInstead, switchUnit } from '../src/unit-switch.js';

const current = {
  levels: [
    {
      unitType: 'workspace',
      id: 'w1',
      slug: 'core',
      name: 'Core',
      isArchived: false,
      hasList: false,
    },
    {
      unitType: 'project',
      id: 'p1',
      slug: 'studio',
      name: 'Studio',
      isArchived: true,
      hasList: true,
    },
  ],
};
const options = {
  items: [
    { id: 'p1', slug: 'studio', name: 'Studio' },
    { id: 'p2', slug: 'website', name: 'Website' },
  ],
  hasMore: false,
};

function show(answer: (path: string) => Response) {
  const calls: string[] = [];
  configureApi({
    baseUrl: 'http://localhost',
    fetch: (request) => {
      const { pathname, search } = new URL(request.url);
      calls.push(pathname + search);
      return Promise.resolve(answer(pathname));
    },
  });
  const queryClient = createShellQueryClient();
  queryClient.setDefaultOptions({ queries: { retry: false } });
  render(
    <ShellProvider
      config={parseRuntimeConfig({
        apiBaseUrl: 'http://localhost',
        tenantPath: '/t/{tenant}',
        unitPaths: ['/w/{workspace}/p/{project}'],
      })}
      auth={{
        loadUser: () =>
          Promise.resolve({
            id: 'eva',
            name: 'Eva',
            email: undefined,
            tenantId: 't1',
            tenantSlug: 'acme',
            logoutUrl: '/x',
            permissions: new Set<string>(),
          }),
        login: () => undefined,
        logout: () => undefined,
      }}
      queryClient={queryClient}
      navigate={() => undefined}
      telemetry={() => undefined}
    >
      <UnitBreadcrumb kinds={{ workspace: 'Workspace', project: 'Project' }} />
    </ShellProvider>,
  );
  return calls;
}

const answers = (path: string) => Response.json(path.endsWith('/current') ? current : options);

afterEach(() => {
  sessionStorage.clear();
  window.history.replaceState(null, '', '/');
});

describe('UnitBreadcrumb', () => {
  beforeEach(() => {
    window.history.replaceState(null, '', '/t/acme/w/core/p/studio/items');
  });

  it('shows the tenant and the units of the path', async () => {
    show(answers);

    expect(await screen.findByTestId('units-project')).toHaveTextContent(
      'Project: Studio Archived',
    );
    expect(screen.getByTestId('units-tenant')).toHaveTextContent('Organisation: acme');
    expect(screen.getByTestId('units-tenant')).toHaveAttribute('href', '/t/acme/');
  });

  it('links a level without a list to its start page', async () => {
    show(answers);

    expect(await screen.findByTestId('units-workspace')).toHaveAttribute('href', '/t/acme/w/core/');
  });

  it('asks the server for the list of a level when it opens, and marks the current unit', async () => {
    const calls = show(answers);

    await userEvent.click(await screen.findByTestId('units-project'));

    expect(await screen.findByTestId('units-project-option-p1')).toHaveAttribute(
      'aria-pressed',
      'true',
    );
    expect(calls).toContain('/api/moderato/units/options?unitType=project&search=');
  });

  it('opens the same page in the chosen unit', async () => {
    show(answers);

    await userEvent.click(await screen.findByTestId('units-project'));
    await userEvent.click(await screen.findByTestId('units-project-option-p2'));

    expect(JSON.parse(sessionStorage.getItem('moderato-unit-switch') ?? '')).toEqual({
      page: '/t/acme/w/core/p/website/items',
      start: '/t/acme/w/core/p/website/',
    });
  });

  it('never offers the choices of the previous search', async () => {
    show(answers);
    await userEvent.click(await screen.findByTestId('units-project'));
    await screen.findByTestId('units-project-option-p2');

    await userEvent.type(screen.getByTestId('units-project-search'), 'w');

    expect(screen.queryByTestId('units-project-option-p2')).not.toBeInTheDocument();
    expect(await screen.findByTestId('units-project-option-p2')).toBeInTheDocument();
  });

  it('says in the list why it could not be loaded', async () => {
    show((path) =>
      path.endsWith('/current') ? answers(path) : new Response(null, { status: 500 }),
    );

    await userEvent.click(await screen.findByTestId('units-project'));

    expect(await screen.findByRole('alert')).not.toBeEmptyDOMElement();
  });

  it('shows only the tenant outside a unit, without a call', async () => {
    window.history.replaceState(null, '', '/t/acme/items');
    const calls = show(answers);

    expect(await screen.findByTestId('units-tenant')).toBeVisible();
    expect(screen.queryByTestId('units-project')).toBeNull();
    expect(calls).toEqual([]);
  });
});

describe('Arriving in another unit', () => {
  const page = '/w/labs/p/web/items';
  const start = '/w/labs/p/web/';
  const router = () => {
    const other = createRoute({ getParentRoute: () => rootRoute, path: '/other' });
    const created = createAppRouter(rootRoute.addChildren([other]), createShellQueryClient(), {
      history: createBrowserHistory(),
    });
    created.update({ ...created.options, basepath: '/w/labs/p/web' });
    return created;
  };

  it('a page that does not exist there gives way to the start page, until the user goes on', async () => {
    switchUnit({ page, start }, (url) => {
      window.history.replaceState(null, '', url);
    });
    const arrived = router();
    arriveInUnit(arrived);
    await arrived.load();

    expect(startPageInstead()).toBe(start);
    expect(startPageInstead('/w/labs/p/web/other')).toBeUndefined();
  });

  it('a page that does not exist is "not found" without a switch', () => {
    window.history.replaceState(null, '', page);
    arriveInUnit(router());

    expect(startPageInstead()).toBeUndefined();
  });

  it('the start page itself never leads to itself', () => {
    switchUnit({ page: start, start }, (url) => {
      window.history.replaceState(null, '', url);
    });
    arriveInUnit(router());

    expect(startPageInstead()).toBeUndefined();
  });
});
