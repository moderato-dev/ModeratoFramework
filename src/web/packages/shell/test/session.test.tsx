import { ApiProblem } from '@moderato-dev/api';
import type { UiComponents } from '@moderato-dev/ui-contracts';
import { useQuery, useSuspenseQuery, type QueryClient } from '@tanstack/react-query';
import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { createMemoryHistory, createRoute, RouterProvider } from '@tanstack/react-router';
import { useState, type ReactNode } from 'react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import {
  appFetch,
  createAppRouter,
  createBffAuth,
  createSessionWatch,
  createShellQueryClient,
  parseRuntimeConfig,
  rootRoute,
  ShellProvider,
  startApp,
  useAuth,
  userQueryKey,
  type SessionChannel,
  type SessionMessage,
} from '../src/index.js';
import { testComponents } from './ui.js';

const components = {
  ...testComponents,
  Dialog: ({
    isOpen,
    title,
    children,
    actions,
  }: {
    isOpen: boolean;
    title: string;
    children: ReactNode;
    actions?: ReactNode;
  }) =>
    isOpen ? (
      <div role="alertdialog" aria-label={title}>
        {children}
        {actions}
      </div>
    ) : null,
  Alert: ({ testId, children }: { testId?: string; children: ReactNode }) => (
    <div data-testid={testId}>{children}</div>
  ),
  Text: ({ children }: { children: ReactNode }) => <p>{children}</p>,
  ToastProvider: ({ children }: { children: ReactNode }) => children,
} as unknown as UiComponents;

const user = { sub: 'u1', name: 'Ada', permissions: [], logoutUrl: '/bff/logout?sid=1' };
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status });

type Listener = (event: MessageEvent<unknown>) => void;

function channelPair(): [SessionChannel, SessionChannel] {
  const listeners: [Set<Listener>, Set<Listener>] = [new Set(), new Set()];
  const make = (own: 0 | 1): SessionChannel => ({
    postMessage: (message: SessionMessage) => {
      for (const listener of listeners[own === 0 ? 1 : 0]) {
        listener({ data: message } as MessageEvent<unknown>);
      }
    },
    addEventListener: (_, listener) => void listeners[own].add(listener),
    close: () => {
      listeners[own].clear();
    },
  });
  return [make(0), make(1)];
}

function Editor() {
  const [text, setText] = useState('');
  const { logout } = useAuth();
  return (
    <label>
      Note
      <input
        value={text}
        onChange={(e) => {
          setText(e.target.value);
        }}
      />
      <button type="button" onClick={logout}>
        Log out
      </button>
    </label>
  );
}

function OrdersPage({ loadOrders }: { loadOrders: () => Promise<string> }) {
  const { data } = useQuery({ queryKey: ['orders'], queryFn: loadOrders, staleTime: Infinity });
  return (
    <>
      <p>{data ?? 'Loading orders'}</p>
      <Editor />
    </>
  );
}

// A page whose first load throws: in the route's loader, or while it renders.
function ordersRouter(
  loadOrders: () => Promise<string>,
  loadsIn: 'loader' | 'component',
  queryClient: QueryClient,
) {
  const ordersQuery = { queryKey: ['orders'], queryFn: loadOrders };
  const orders = createRoute({
    getParentRoute: () => rootRoute,
    path: '/',
    ...(loadsIn === 'loader' && {
      loader: () => queryClient.query({ ...ordersQuery, staleTime: 'static' }),
    }),
    component: function SuspenseOrdersPage() {
      return <p>{useSuspenseQuery(ordersQuery).data}</p>;
    },
  });
  const router = createAppRouter(rootRoute.addChildren([orders]), queryClient, {
    history: createMemoryHistory({ initialEntries: ['/'] }),
  });
  return <RouterProvider router={router} />;
}

// `responses`: what `/bff/user` answers per call; the last one repeats.
function setup(
  responses: (() => Response | Promise<Response>)[],
  channel?: SessionChannel,
  standalone = false,
  page: ReactNode | ((queryClient: QueryClient) => ReactNode) = <Editor />,
) {
  const fetch = vi.fn(() => (responses.length > 1 ? responses.shift()! : responses[0]!)());
  const assign = vi.fn();
  const open = vi.fn();
  const auth = createBffAuth({
    bffBaseUrl: '',
    fetch: fetch as unknown as typeof globalThis.fetch,
    assign,
    currentLocation: () => '/notes?x=1',
  });
  const queryClient = createShellQueryClient();
  const watch = createSessionWatch({
    auth,
    createChannel: () => channel,
    open,
    isStandaloneIos: () => standalone,
  });
  render(
    <ShellProvider
      config={parseRuntimeConfig({ apiBaseUrl: '/api' })}
      auth={auth}
      queryClient={queryClient}
      components={components}
      navigate={() => undefined}
      telemetry={() => undefined}
      sessionWatch={watch}
    >
      {typeof page === 'function' ? page(queryClient) : page}
    </ShellProvider>,
  );
  return { fetch, assign, open, watch, queryClient };
}

const backInTheTab = () => document.dispatchEvent(new Event('visibilitychange'));

afterEach(() => vi.restoreAllMocks());

describe('The session-expired dialog', () => {
  it('shows the session-expired dialog and keeps the form when the tab returns and /bff/user answers 401', async () => {
    const { assign, open } = setup([() => json(user), () => json({}, 401)]);
    await userEvent.type(await screen.findByLabelText('Note'), 'draft');

    backInTheTab();

    expect(
      await screen.findByRole('alertdialog', { name: 'You have been signed out' }),
    ).toBeTruthy();
    expect(screen.getByLabelText('Note')).toHaveValue('draft');
    await userEvent.click(screen.getByRole('button', { name: 'Sign in' }));
    expect(open).toHaveBeenCalledWith('/bff/login?returnUrl=%2Fbff%2Fsigned-in');
    expect(assign).not.toHaveBeenCalled();
  });

  it('does not close the dialog on a signed-in message while /bff/user still answers 401', async () => {
    const [here, other] = channelPair();
    setup([() => json(user), () => json({}, 401)], here);
    await screen.findByLabelText('Note');
    backInTheTab();
    await screen.findByRole('alertdialog');

    other.postMessage('signed-in');

    await waitFor(() => {
      expect(screen.getByRole('alertdialog')).toBeTruthy();
    });
  });

  it('keeps the page on a signed-in message when /bff/user fails with a server error', async () => {
    const [here, other] = channelPair();
    const { fetch } = setup([() => json(user), () => json({}, 503)], here);
    await userEvent.type(await screen.findByLabelText('Note'), 'draft');

    other.postMessage('signed-in');
    await waitFor(() => {
      expect(fetch).toHaveBeenCalledTimes(2);
    });

    expect(screen.queryByRole('alertdialog')).toBeNull();
    expect(screen.getByLabelText('Note')).toHaveValue('draft');
  });

  it('tells the other tabs when this tab logs out', async () => {
    const [here, other] = channelPair();
    const heard = vi.fn();
    other.addEventListener('message', (event) => {
      heard(event.data);
    });
    const { assign } = setup([() => json(user)], here);

    await userEvent.click(await screen.findByRole('button', { name: 'Log out' }));

    expect(heard).toHaveBeenCalledWith('signed-out');
    expect(assign).toHaveBeenCalledWith('/bff/logout?sid=1&returnUrl=%2F');
  });

  it('shows it when an API call answers 401', async () => {
    const { watch } = setup([() => json(user)]);
    await screen.findByLabelText('Note');

    watch.expire();

    expect(await screen.findByRole('alertdialog')).toBeTruthy();
  });

  it('closes the dialog when another tab signs in', async () => {
    const [here, other] = channelPair();
    setup([() => json(user), () => json({}, 401), () => json(user)], here);
    await screen.findByLabelText('Note');
    backInTheTab();
    await screen.findByRole('alertdialog');

    other.postMessage('signed-in');

    await waitFor(() => {
      expect(screen.queryByRole('alertdialog')).toBeNull();
    });
    expect(screen.getByLabelText('Note')).toBeTruthy();
  });

  it('shows the dialog when the user signs out in another tab', async () => {
    const [here, other] = channelPair();
    setup([() => json(user)], here);
    await screen.findByLabelText('Note');

    other.postMessage('signed-out');

    expect(await screen.findByRole('alertdialog')).toBeTruthy();
  });

  it('treats a network error as offline, not signed out', async () => {
    const { fetch } = setup([
      () => json(user),
      () => Promise.reject(new TypeError('Failed to fetch')),
    ]);
    await screen.findByLabelText('Note');

    backInTheTab();
    await waitFor(() => {
      expect(fetch).toHaveBeenCalledTimes(2);
    });
    window.dispatchEvent(new Event('online'));
    await waitFor(() => {
      expect(fetch).toHaveBeenCalledTimes(3);
    });

    expect(screen.queryByRole('alertdialog')).toBeNull();
  });

  it('re-signs in in the same window in standalone iOS', async () => {
    const { assign, open } = setup([() => json(user), () => json({}, 401)], undefined, true);
    await screen.findByLabelText('Note');
    backInTheTab();

    await userEvent.click(await screen.findByRole('button', { name: 'Sign in' }));

    expect(assign).toHaveBeenCalledWith('/bff/login?returnUrl=%2Fnotes%3Fx%3D1');
    expect(open).not.toHaveBeenCalled();
  });

  it('a user check started before the session expired does not close the dialog', async () => {
    let answer: (response: Response) => void = () => undefined;
    const fetch = vi.fn(() => new Promise<Response>((resolve) => (answer = resolve)));
    const watch = createSessionWatch({ auth: createBffAuth({ bffBaseUrl: '', fetch }) });

    const pending = watch.check();
    watch.expire();
    answer(json(user));
    await pending;

    expect(watch.isExpired()).toBe(true);
  });

  it('a user check started before another tab signed out does not close the dialog', async () => {
    const [mine, other] = channelPair();
    let answer: (response: Response) => void = () => undefined;
    const fetch = vi.fn(() => new Promise<Response>((resolve) => (answer = resolve)));
    const watch = createSessionWatch({
      auth: createBffAuth({ bffBaseUrl: '', fetch }),
      createChannel: () => mine,
    });
    const stop = watch.start();

    const pending = watch.check();
    other.postMessage('signed-out');
    answer(json(user));
    await pending;
    stop();

    expect(watch.isExpired()).toBe(true);
  });

  it('a later check does not reload the user after a signed-in message whose check failed on the network', async () => {
    const [mine, other] = channelPair();
    const responses = [
      () => Promise.reject(new TypeError('Failed to fetch')),
      () => Promise.resolve(json(user)),
    ];
    const fetch = vi.fn(() => responses.shift()?.() ?? Promise.resolve(json(user)));
    const watch = createSessionWatch({
      auth: createBffAuth({ bffBaseUrl: '', fetch }),
      createChannel: () => mine,
    });
    const reloaded = vi.fn();
    watch.onSignedIn(reloaded);
    const stop = watch.start();

    other.postMessage('signed-in');
    await waitFor(() => {
      expect(fetch).toHaveBeenCalledTimes(1);
    });
    await watch.check();
    stop();

    expect(reloaded).not.toHaveBeenCalled();
  });

  it('does nothing in an app without sign-in', () => {
    const watch = createSessionWatch({ auth: false });

    watch.expire();

    expect(watch.isExpired()).toBe(false);
  });
});

describe('Signing in again in another tab', () => {
  // The first load answers at once, the next one waits: the test sees what is on screen meanwhile.
  function ordersOf(first: string) {
    let answer: (orders: string) => void = () => undefined;
    const loadOrders = vi
      .fn<() => Promise<string>>()
      .mockResolvedValueOnce(first)
      .mockImplementation(() => new Promise((resolve) => (answer = resolve)));
    return {
      loadOrders,
      answer: (orders: string) => {
        answer(orders);
      },
    };
  }

  it.each([
    ['a different user', { ...user, sub: 'u2', name: 'Grace' }],
    [
      'the same user in a different tenant',
      { ...user, tenantId: '0193f000-0000-7000-8000-00000000000b' },
    ],
  ])('as %s takes the previous data off the screen and loads it again', async (_, next) => {
    const [here, other] = channelPair();
    const { loadOrders, answer } = ordersOf("Ada's orders");
    const { queryClient } = setup(
      [() => json(user), () => json(next)],
      here,
      false,
      <OrdersPage loadOrders={loadOrders} />,
    );
    await screen.findByText("Ada's orders");
    queryClient.setQueryData(['invoices'], 'data of a page visited before');

    other.postMessage('signed-in');

    expect(await screen.findByText('Loading orders')).toBeTruthy();
    expect(queryClient.getQueryData(['invoices'])).toBeUndefined();
    answer('Orders of the next session');
    expect(await screen.findByText('Orders of the next session')).toBeTruthy();
  });

  it.each([
    ['a different user', { ...user, sub: 'u2', name: 'Grace' }],
    [
      'the same user in a different tenant',
      { ...user, tenantId: '0193f000-0000-7000-8000-00000000000b' },
    ],
  ])(
    'as %s through an ordinary page load shows that user when the tab returns',
    async (_, next) => {
      const { loadOrders, answer } = ordersOf("Ada's orders");
      const { queryClient } = setup(
        [() => json(user), () => json(next)],
        undefined,
        false,
        <OrdersPage loadOrders={loadOrders} />,
      );
      await screen.findByText("Ada's orders");

      backInTheTab();

      expect(await screen.findByText('Loading orders')).toBeTruthy();
      expect(queryClient.getQueryData(userQueryKey)).toMatchObject({
        id: next.sub,
        name: next.name,
      });
      answer('Orders of the next session');
      expect(await screen.findByText('Orders of the next session')).toBeTruthy();
    },
  );

  it('as the same user keeps the data and the form, with the reloaded user', async () => {
    const [here, other] = channelPair();
    const { loadOrders } = ordersOf("Ada's orders");
    const { queryClient } = setup(
      [() => json(user), () => json({ ...user, name: 'Ada Lovelace' })],
      here,
      false,
      <OrdersPage loadOrders={loadOrders} />,
    );
    await screen.findByText("Ada's orders");
    await userEvent.type(screen.getByLabelText('Note'), 'draft');

    other.postMessage('signed-in');
    await waitFor(() => {
      expect(queryClient.getQueryData(userQueryKey)).toMatchObject({ name: 'Ada Lovelace' });
    });

    expect(screen.getByText("Ada's orders")).toBeTruthy();
    expect(screen.getByLabelText('Note')).toHaveValue('draft');
    expect(loadOrders).toHaveBeenCalledTimes(1);
  });

  it('as the same user loads what the ended session refused', async () => {
    const [here, other] = channelPair();
    const loadOrders = vi
      .fn<() => Promise<string>>()
      .mockRejectedValueOnce(new ApiProblem(401, {}))
      .mockResolvedValue("Ada's orders");
    setup([() => json(user)], here, false, <OrdersPage loadOrders={loadOrders} />);
    await waitFor(() => {
      expect(loadOrders).toHaveBeenCalledTimes(1);
    });
    expect(await screen.findByText('Loading orders')).toBeTruthy();

    other.postMessage('signed-in');

    expect(await screen.findByText("Ada's orders")).toBeTruthy();
  });

  it.each(['loader', 'component'] as const)(
    'as the same user shows the page whose %s the ended session refused',
    async (loadsIn) => {
      const [here, other] = channelPair();
      const loadOrders = vi
        .fn<() => Promise<string>>()
        .mockRejectedValueOnce(new ApiProblem(401, {}))
        .mockResolvedValue("Ada's orders");
      setup([() => json(user)], here, false, (queryClient) =>
        ordersRouter(loadOrders, loadsIn, queryClient),
      );
      expect(await screen.findByTestId('problem')).toBeTruthy();

      other.postMessage('signed-in');

      expect(await screen.findByText("Ada's orders")).toBeTruthy();
      expect(screen.queryByTestId('problem')).toBeNull();
    },
  );
});

describe('startApp', () => {
  it('opens the session-expired dialog when the API answers 401', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn((input: Request | string) => {
        const url = typeof input === 'string' ? input : input.url;
        if (url.endsWith('/config.json')) {
          return Promise.resolve(Response.json({ apiBaseUrl: 'https://api.example' }));
        }
        if (url.endsWith('/bff/user')) {
          return Promise.resolve(json(user));
        }
        return Promise.resolve(
          Response.json(
            { status: 401, title: 'Unauthorized' },
            { status: 401, headers: { 'content-type': 'application/problem+json' } },
          ),
        );
      }),
    );
    const queryClient = createShellQueryClient();
    const router = createAppRouter(
      rootRoute.addChildren([
        createRoute({ getParentRoute: () => rootRoute, path: '/', component: Editor }),
      ]),
      queryClient,
      { history: createMemoryHistory({ initialEntries: ['/'] }) },
    );
    const container = document.body.appendChild(document.createElement('div'));
    await startApp({ router, queryClient, components, container });
    await screen.findByLabelText('Note');

    await appFetch('/ping').catch(() => undefined);

    expect(
      await screen.findByRole('alertdialog', { name: 'You have been signed out' }),
    ).toBeTruthy();
    vi.unstubAllGlobals();
  });
});
