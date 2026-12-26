import { useQuery } from '@tanstack/react-query';
import { createMemoryHistory, createRoute } from '@tanstack/react-router';
import { screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { afterEach, describe, expect, it, vi } from 'vitest';
import {
  appFetch,
  createAppRouter,
  createShellQueryClient,
  rootRoute,
  sessionChannelName,
  startApp,
} from '../src/index.js';

const reason = 'This needs a second step.';
const user = { sub: 'u1', name: 'Ada', permissions: [], logoutUrl: '/bff/logout?sid=1' };

const problem = (parameters: object) =>
  Response.json(
    {
      status: 401,
      title: 'Unauthorized',
      detail: reason,
      code: 'bff.second-step-required',
      parameters,
    },
    { status: 401, headers: { 'content-type': 'application/problem+json' } },
  );

function Page() {
  const { data } = useQuery({
    queryKey: ['orders'],
    queryFn: () => appFetch<string>('/orders'),
  });
  return (
    <>
      <p data-testid="orders">{data ?? 'none'}</p>
      <input data-testid="note" />
    </>
  );
}

// The orders need `parameters` until `isMet` says otherwise.
async function start(parameters: object) {
  const state = { isMet: false };
  vi.stubGlobal(
    'fetch',
    vi.fn((input: Request | string) => {
      const url = typeof input === 'string' ? input : input.url;
      if (url.endsWith('/config.json')) {
        return Promise.resolve(Response.json({ apiBaseUrl: 'https://api.example' }));
      }
      if (url.endsWith('/bff/user')) {
        return Promise.resolve(Response.json(user));
      }
      return Promise.resolve(state.isMet ? Response.json('three orders') : problem(parameters));
    }),
  );
  const open = vi.spyOn(window, 'open').mockReturnValue(null);
  const queryClient = createShellQueryClient();
  const page = createRoute({ getParentRoute: () => rootRoute, path: '/', component: Page });
  const router = createAppRouter(rootRoute.addChildren([page]), queryClient, {
    history: createMemoryHistory({ initialEntries: ['/'] }),
  });
  const container = document.body.appendChild(document.createElement('div'));
  await startApp({ router, queryClient, container });
  return { state, open };
}

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
  document.body.replaceChildren();
});

describe('The extra sign-in step', () => {
  it('asks it over the page, says why, and goes on after the sign-in in the other tab', async () => {
    const { state, open } = await start({ stepUp: 'second-step,300' });
    expect(await screen.findByTestId('step-up')).toHaveTextContent(reason);
    expect(screen.queryByTestId('session-expired')).not.toBeInTheDocument();

    await userEvent.click(screen.getByTestId('step-up-sign-in'));

    expect(open).toHaveBeenCalledWith(
      `/bff/login?returnUrl=${encodeURIComponent('/bff/signed-in?step-up=second-step%2C300')}`,
      '_blank',
    );
    state.isMet = true;
    new BroadcastChannel(sessionChannelName).postMessage('signed-in');
    await waitFor(() => {
      expect(screen.queryByTestId('step-up')).not.toBeInTheDocument();
      expect(screen.getByTestId('orders')).toHaveTextContent('three orders');
    });
  });

  it('signs in with the provider that the part of the app needs', async () => {
    const { open } = await start({ stepUp: 'again', scheme: 'staff' });

    await userEvent.click(await screen.findByTestId('step-up-sign-in'));

    expect(open.mock.calls[0]?.[0]).toMatch(/^\/bff\/login\?scheme=staff&returnUrl=/);
  });

  it('goes back to the page as it was when the user cancels', async () => {
    await start({ stepUp: 'again' });
    await screen.findByTestId('step-up');

    await userEvent.click(screen.getByTestId('step-up-cancel'));

    await waitFor(() => {
      expect(screen.queryByTestId('step-up')).not.toBeInTheDocument();
    });
    expect(screen.getByTestId('note')).toBeInTheDocument();
  });
});
