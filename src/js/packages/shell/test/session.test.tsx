import type { UiComponents } from '@moderato-dev/ui-contracts';
import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { useState, type ReactNode } from 'react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import {
  createBffAuth,
  createSessionWatch,
  createShellQueryClient,
  parseRuntimeConfig,
  ShellProvider,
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
  Text: ({ children }: { children: ReactNode }) => <p>{children}</p>,
  ToastProvider: ({ children }: { children: ReactNode }) => children,
} as unknown as UiComponents;

const user = { sub: 'u1', name: 'Ada', permissions: [], logoutUrl: '/bff/logout?sid=1' };
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status });

type Listener = (event: MessageEvent<unknown>) => void;

/** Two tabs of one browser: what one posts the other hears. */
function channelPair(): [SessionChannel, SessionChannel] {
  const listeners: [Set<Listener>, Set<Listener>] = [new Set(), new Set()];
  const make = (own: 0 | 1): SessionChannel => ({
    postMessage: (message: SessionMessage) => {
      for (const listener of listeners[own === 0 ? 1 : 0]) listener({ data: message } as MessageEvent<unknown>);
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
  return (
    <label>
      Note
      <input
        value={text}
        onChange={(e) => {
          setText(e.target.value);
        }}
      />
    </label>
  );
}

/** `responses`: what `/bff/user` answers per call; the last one repeats. */
function setup(responses: (() => Response | Promise<Response>)[], channel?: SessionChannel, standalone = false) {
  const fetch = vi.fn(() => (responses.length > 1 ? responses.shift()! : responses[0]!)());
  const assign = vi.fn();
  const open = vi.fn();
  const auth = createBffAuth({
    bffBaseUrl: '',
    fetch: fetch as unknown as typeof globalThis.fetch,
    assign,
    currentLocation: () => '/notes?x=1',
  });
  const watch = createSessionWatch({ auth, createChannel: () => channel, open, isStandaloneIos: () => standalone });
  render(
    <ShellProvider
      config={parseRuntimeConfig({ apiBaseUrl: '/api' })}
      auth={auth}
      queryClient={createShellQueryClient()}
      components={components}
      navigate={() => undefined}
      telemetry={() => undefined}
      sessionWatch={watch}
    >
      <Editor />
    </ShellProvider>,
  );
  return { fetch, assign, open, watch };
}

const backInTheTab = () => document.dispatchEvent(new Event('visibilitychange'));

afterEach(() => vi.restoreAllMocks());

describe('The session-expired dialog', () => {
  it('shows the session-expired dialog on a 401 and keeps the form', async () => {
    const { assign, open } = setup([() => json(user), () => json({}, 401)]);
    await userEvent.type(await screen.findByLabelText('Note'), 'draft');

    backInTheTab();

    expect(await screen.findByRole('alertdialog', { name: 'You have been signed out' })).toBeTruthy();
    expect(screen.getByLabelText('Note')).toHaveValue('draft');
    await userEvent.click(screen.getByRole('button', { name: 'Sign in' }));
    expect(open).toHaveBeenCalledWith('/bff/login?returnUrl=%2Fbff%2Fsigned-in');
    expect(assign).not.toHaveBeenCalled();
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
    const { fetch } = setup([() => json(user), () => Promise.reject(new TypeError('Failed to fetch'))]);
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

  it('does nothing in an app without sign-in', () => {
    const watch = createSessionWatch({ auth: false });

    watch.expire();

    expect(watch.isExpired()).toBe(false);
  });
});
