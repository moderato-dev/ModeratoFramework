import { ApiProblem } from '@moderato-dev/api';
import { Button, Form, Text, TextField } from '@moderato-dev/ui-contracts/components';
import { useForm } from '@tanstack/react-form';
import {
  createBrowserHistory,
  createMemoryHistory,
  createRoute,
  Link,
  RouterProvider,
  useNavigate,
  type RouterHistory,
} from '@tanstack/react-router';
import { render, screen, waitFor, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { useState, type ReactNode } from 'react';
import { describe, expect, it, vi } from 'vitest';
import {
  appFetch,
  Authorized,
  bindField,
  configureApi,
  createAppRouter,
  createShellQueryClient,
  listSearch,
  useRouteParams,
  useRouteSearch,
  defineFeature,
  parseRuntimeConfig,
  rootRoute,
  routesOf,
  shouldRetry,
  startApp,
  ShellProvider,
  UnsavedChangesGuard,
  useAuth,
  useNavigation,
  type BffAuth,
  type User,
} from '../src/index.js';

const ada: User = {
  id: 'u1',
  name: 'Ada',
  email: undefined,
  tenantId: undefined,
  tenantSlug: undefined,
  permissions: new Set(['accounts.read']),
  logoutUrl: '/bff/logout?sid=1',
};

const searchSchema = listSearch();

const searchRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'search/$kind',
  validateSearch: searchSchema,
  component: SearchPage,
});

function SearchPage() {
  const { page } = useRouteSearch(searchRoute);
  const { kind } = useRouteParams(searchRoute);
  const next: number = page + 1;
  return <p>{`${kind} page ${String(page)}, next ${String(next)}`}</p>;
}

const accounts = defineFeature({
  id: 'accounts',
  routes: [
    createRoute({
      getParentRoute: () => rootRoute,
      path: '/',
      component: () => <Link to="/accounts">Accounts</Link>,
    }),
    createRoute({ getParentRoute: () => rootRoute, path: 'accounts', component: AccountsPage }),
    createRoute({
      getParentRoute: () => rootRoute,
      path: 'rename',
      component: () => <RenamePage navigateAfterSave="inSubmit" />,
    }),
    createRoute({
      getParentRoute: () => rootRoute,
      path: 'rename-later',
      component: () => <RenamePage navigateAfterSave="onSuccess" />,
    }),
    searchRoute,
    createRoute({
      getParentRoute: () => rootRoute,
      path: 'broken',
      component: () => {
        throw ApiProblem.from(503, { status: 503, title: 'Unavailable', traceId: 'trace-9' });
      },
    }),
  ],
  navigation: [
    { label: 'Accounts', to: '/accounts', permission: 'accounts.read' },
    { label: 'Audit', to: '/audit', permission: 'audit.read' },
    { label: 'Reports', to: '/reports', permission: (granted) => granted.has('accounts.read') },
    { label: 'Exports', to: '/exports', permission: (granted) => granted.has('exports.read') },
    {
      label: 'Stock',
      to: '/stock',
      permission: 'stock.read',
      isAllowed: () => Promise.resolve(true),
    },
    {
      label: 'Prices',
      to: '/prices',
      permission: 'prices.read',
      isAllowed: () => Promise.reject(new Error('No unit')),
    },
  ],
});

function AccountsPage() {
  const [dirty, setDirty] = useState(false);
  return (
    <>
      <h1>Accounts</h1>
      <Button
        onPress={() => {
          setDirty(true);
        }}
      >
        Edit
      </Button>
      <Link to="/">Home</Link>
      <Authorized permission="accounts.close" fallback={<Text>Read only</Text>}>
        <Button>Close account</Button>
      </Authorized>
      <UnsavedChangesGuard when={dirty} />
    </>
  );
}

function RenamePage({ navigateAfterSave }: { navigateAfterSave: 'inSubmit' | 'onSuccess' }) {
  const navigate = useNavigate();
  const form = useForm({
    defaultValues: { name: 'Daily' },
    onSubmit: async ({ value, formApi }) => {
      if (navigateAfterSave === 'inSubmit') {
        await Promise.resolve();
        await navigate({ to: '/' });
        return;
      }
      setTimeout(() => {
        formApi.reset(value);
        void navigate({ to: '/' });
      }, 10);
    },
  });
  return (
    <Form aria-label="Rename" onSubmit={() => void form.handleSubmit()}>
      <form.Field name="name">
        {(field) => <TextField label="Name" {...bindField<string>(field)} />}
      </form.Field>
      <Button type="submit">Save</Button>
      <Link to="/">Home</Link>
      <Button onPress={() => void navigate({ to: '.', search: { tab: 'history' } })}>
        History tab
      </Button>
      <UnsavedChangesGuard form={form} />
    </Form>
  );
}

function Layout({ children }: { children: ReactNode }) {
  const items = useNavigation([accounts]);
  return (
    <>
      <nav aria-label="Main">
        {items.map((i) => (
          <a key={i.to} href={i.to}>
            {i.label}
          </a>
        ))}
      </nav>
      <main>{children}</main>
    </>
  );
}

function renderApp(
  path: string,
  user: User | null = ada,
  history: RouterHistory = createMemoryHistory({ initialEntries: [path] }),
) {
  const queryClient = createShellQueryClient();
  const router = createAppRouter(rootRoute.addChildren(routesOf([accounts])), queryClient, {
    history,
  });
  const login = vi.fn();
  const auth: BffAuth = { loadUser: () => Promise.resolve(user), login, logout: vi.fn() };
  render(
    <ShellProvider
      config={parseRuntimeConfig({ apiBaseUrl: '/api' })}
      auth={auth}
      queryClient={queryClient}
      navigate={vi.fn()}
      layout={Layout}
      loading={<p>Signing in…</p>}
      telemetry={vi.fn()}
    >
      <RouterProvider router={router} />
    </ShellProvider>,
  );
  return { login, router };
}

describe('The shell', () => {
  it('renders a feature page inside the layout once the user is known', async () => {
    renderApp('/accounts');
    expect(screen.getByText('Signing in…')).toBeInTheDocument();
    expect(await screen.findByRole('heading', { name: 'Accounts' })).toBeInTheDocument();
  });

  it('sends a visitor without a session to login', async () => {
    const { login } = renderApp('/accounts', null);
    await waitFor(() => {
      expect(login).toHaveBeenCalled();
    });
  });

  it('shows only the navigation the user is allowed to use', async () => {
    renderApp('/accounts');
    const nav = await screen.findByRole('navigation', { name: 'Main' });
    expect(nav).toHaveTextContent('Accounts');
    expect(nav).toHaveTextContent('Reports');
    expect(nav).not.toHaveTextContent('Audit');
    expect(nav).not.toHaveTextContent('Exports');
  });

  it('asks the app about an entry the permissions of the user do not settle', async () => {
    renderApp('/accounts');
    const nav = await screen.findByRole('navigation', { name: 'Main' });
    await waitFor(() => {
      expect(nav).toHaveTextContent('Stock');
    });
    expect(nav).not.toHaveTextContent('Prices');
  });

  it('hides actions without permission', async () => {
    renderApp('/accounts');
    expect(await screen.findByText('Read only')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Close account' })).not.toBeInTheDocument();
  });

  it('asks before leaving a page with unsaved changes', async () => {
    const { router } = renderApp('/accounts');
    await userEvent.click(await screen.findByRole('button', { name: 'Edit' }));
    await userEvent.click(screen.getByRole('link', { name: 'Home' }));
    const dialog = await screen.findByRole('alertdialog', { name: 'Leave without saving?' });
    await userEvent.click(screen.getByRole('button', { name: 'Stay' }));
    expect(dialog).not.toBeInTheDocument();
    expect(router.state.location.pathname).toBe('/accounts');
    await userEvent.click(screen.getByRole('link', { name: 'Home' }));
    await userEvent.click(await screen.findByRole('button', { name: 'Leave' }));
    await waitFor(() => {
      expect(router.state.location.pathname).toBe('/');
    });
  });

  it('asks before leaving a form that differs from its original values', async () => {
    const { router } = renderApp('/rename');
    const name = await screen.findByLabelText('Name');
    await userEvent.type(name, 'x');
    await userEvent.click(screen.getByRole('link', { name: 'Home' }));
    await userEvent.click(await screen.findByRole('button', { name: 'Stay' }));
    expect(router.state.location.pathname).toBe('/rename');
    await userEvent.type(name, '{Backspace}');
    await userEvent.click(screen.getByRole('link', { name: 'Home' }));
    await waitFor(() => {
      expect(router.state.location.pathname).toBe('/');
    });
    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument();
  });

  it('lets a form navigate away once it is saved', async () => {
    const { router } = renderApp('/rename');
    await userEvent.type(await screen.findByLabelText('Name'), 'x');
    await userEvent.click(screen.getByRole('button', { name: 'Save' }));
    await waitFor(() => {
      expect(router.state.location.pathname).toBe('/');
    });
    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument();
  });

  it('lets a form navigate from the save callback once it is reset to the saved values', async () => {
    const { router } = renderApp('/rename-later');
    await userEvent.type(await screen.findByLabelText('Name'), 'x');
    await userEvent.click(screen.getByRole('button', { name: 'Save' }));
    await waitFor(() => {
      expect(router.state.location.pathname).toBe('/');
    });
    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument();
  });

  it('does not ask when only the search of the same page changes', async () => {
    const { router } = renderApp('/rename');
    await userEvent.type(await screen.findByLabelText('Name'), 'x');
    await userEvent.click(screen.getByRole('button', { name: 'History tab' }));
    await waitFor(() => {
      expect(router.state.location.search).toEqual({ tab: 'history' });
    });
    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument();
    expect(screen.getByLabelText('Name')).toHaveValue('Dailyx');
  });

  it('asks the browser before closing the tab with unsaved changes', async () => {
    window.history.replaceState(null, '', '/rename');
    renderApp('/rename', ada, createBrowserHistory());
    const close = () => {
      const event = new Event('beforeunload', { cancelable: true });
      window.dispatchEvent(event);
      return event.defaultPrevented;
    };
    const name = await screen.findByLabelText('Name');
    try {
      expect(close()).toBe(false);
      await userEvent.type(name, 'x');
      expect(close()).toBe(true);
    } finally {
      window.history.replaceState(null, '', '/');
    }
  });

  it('shows a route error with its trace id and a retry, keeping the layout', async () => {
    renderApp('/broken');
    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('The server could not handle the request. Try again later.');
    expect(alert).toHaveTextContent('Reference: trace-9');
    expect(screen.getByRole('button', { name: 'Try again' })).toBeInTheDocument();
    expect(screen.getByRole('navigation', { name: 'Main' })).toBeInTheDocument();
  });

  it('gives pages their typed search and path params without a registered router', async () => {
    renderApp('/search/customers?page=3');
    expect(await screen.findByText('customers page 3, next 4')).toBeInTheDocument();
  });

  it('shows page not found for an unknown address', async () => {
    renderApp('/nope');
    expect(await screen.findByRole('heading', { name: 'Page not found' })).toBeInTheDocument();
  });
});

describe('An app without sign-in (auth: false)', () => {
  function renderPublicApp(path: string) {
    const fetchSpy = vi.spyOn(globalThis, 'fetch');
    const queryClient = createShellQueryClient();
    const router = createAppRouter(rootRoute.addChildren(routesOf([accounts])), queryClient, {
      history: createMemoryHistory({ initialEntries: [path] }),
    });
    render(
      <ShellProvider
        config={parseRuntimeConfig({ apiBaseUrl: '/api', idleTimeoutMinutes: 1 })}
        auth={false}
        queryClient={queryClient}
        navigate={vi.fn()}
        layout={Layout}
        telemetry={vi.fn()}
      >
        <RouterProvider router={router} />
      </ShellProvider>,
    );
    return { fetchSpy };
  }

  it('renders the page at once without calling the BFF', async () => {
    const { fetchSpy } = renderPublicApp('/accounts');
    expect(await screen.findByRole('heading', { name: 'Accounts' })).toBeInTheDocument();
    expect(fetchSpy).not.toHaveBeenCalled();
    fetchSpy.mockRestore();
  });

  it('shows every navigation entry and action: the API decides, there is no user to check', async () => {
    renderPublicApp('/accounts');
    const nav = await screen.findByRole('navigation', { name: 'Main' });
    expect(nav).toHaveTextContent('Audit');
    expect(screen.getByRole('button', { name: 'Close account' })).toBeInTheDocument();
  });

  it('has no user: useAuth says the app runs without sign-in', async () => {
    const telemetry = vi.fn();
    function UserName() {
      return <p>{useAuth().user.name}</p>;
    }
    vi.spyOn(console, 'error').mockImplementation(() => undefined);
    render(
      <ShellProvider
        config={parseRuntimeConfig({ apiBaseUrl: '/api' })}
        auth={false}
        queryClient={createShellQueryClient()}
        navigate={vi.fn()}
        telemetry={telemetry}
      >
        <UserName />
      </ShellProvider>,
    );
    await waitFor(() => {
      expect(
        telemetry.mock.calls.map(([event]) => (event as { message?: string }).message),
      ).toContainEqual(expect.stringContaining('without sign-in'));
    });
    vi.mocked(console.error).mockRestore();
  });
});

describe('startApp for a user over the rate limit', () => {
  it('says when to try again instead of an empty page, and opens the app on a retry', async () => {
    vi.spyOn(console, 'error').mockImplementation(() => undefined);
    let isLimited = true;
    vi.stubGlobal(
      'fetch',
      vi.fn((input: Request | string) => {
        const url = typeof input === 'string' ? input : input.url;
        if (url.endsWith('/config.json')) {
          return Promise.resolve(Response.json({ apiBaseUrl: 'https://api.example' }));
        }
        return Promise.resolve(
          isLimited
            ? Response.json(
                { status: 429, title: 'Too Many Requests' },
                { status: 429, headers: { 'Retry-After': '42' } },
              )
            : Response.json({ sub: 'u1', name: 'Ada', permissions: [], logoutUrl: '/bff/logout' }),
        );
      }),
    );
    const queryClient = createShellQueryClient();
    const router = createAppRouter(rootRoute.addChildren(routesOf([accounts])), queryClient, {
      history: createMemoryHistory({ initialEntries: ['/accounts'] }),
    });
    const container = document.createElement('div');
    document.body.append(container);
    await startApp({ router, queryClient, container });

    expect(await screen.findByTestId('problem')).toHaveTextContent(
      'Too many requests. Wait 42 seconds and try again.',
    );
    isLimited = false;
    await userEvent.click(screen.getByTestId('problem-retry'));
    expect(await screen.findByRole('heading', { name: 'Accounts' })).toBeInTheDocument();

    container.remove();
    vi.unstubAllGlobals();
    vi.mocked(console.error).mockRestore();
  });
});

describe('startApp without sign-in', () => {
  it('shows a 401 as a logged problem: no login redirect, no BFF call', async () => {
    const sendBeacon = vi.fn(() => true);
    vi.stubGlobal('navigator', { sendBeacon, userAgent: 'test' });
    const calls: string[] = [];
    vi.stubGlobal(
      'fetch',
      vi.fn((input: Request | string) => {
        const url = typeof input === 'string' ? input : input.url;
        calls.push(url);
        return Promise.resolve(
          url.endsWith('/config.json')
            ? Response.json({ apiBaseUrl: 'https://api.example', telemetryEndpoint: '/telemetry' })
            : Response.json(
                { status: 401, title: 'Unauthorized' },
                { status: 401, headers: { 'content-type': 'application/problem+json' } },
              ),
        );
      }),
    );
    const queryClient = createShellQueryClient();
    const router = createAppRouter(rootRoute.addChildren(routesOf([accounts])), queryClient, {
      history: createMemoryHistory({ initialEntries: ['/accounts'] }),
    });
    const container = document.createElement('div');
    await startApp({ router, queryClient, container, signIn: false });
    await within(container).findByRole('heading', { name: 'Accounts' });

    await expect(appFetch('/ping')).rejects.toBeInstanceOf(ApiProblem);

    expect(sendBeacon).toHaveBeenCalledWith('/telemetry', expect.any(Blob));
    expect(calls.some((url) => url.includes('/bff'))).toBe(false);
    vi.unstubAllGlobals();
  });
});

describe('The app API client', () => {
  it('can be declared before startup and is created on first use', async () => {
    const fetch = vi.fn<(request: Request) => Promise<Response>>(() =>
      Promise.resolve(Response.json({ ok: true })),
    );
    configureApi({ baseUrl: 'https://api.example', fetch });
    await expect(appFetch('/ping')).resolves.toEqual({ ok: true });
    expect(fetch.mock.calls[0]![0].headers.get('X-CSRF')).toBe('1');
  });

  it('retries only network and server failures, twice', () => {
    expect(shouldRetry(0, ApiProblem.network(new TypeError('offline')))).toBe(true);
    expect(shouldRetry(1, ApiProblem.from(503, { status: 503, title: 'x' }))).toBe(true);
    expect(shouldRetry(2, ApiProblem.from(503, { status: 503, title: 'x' }))).toBe(false);
    expect(shouldRetry(0, ApiProblem.from(404, { status: 404, title: 'x' }))).toBe(false);
    expect(shouldRetry(0, ApiProblem.from(429, undefined))).toBe(false);
    expect(shouldRetry(0, new Error('bug'))).toBe(false);
  });
});
