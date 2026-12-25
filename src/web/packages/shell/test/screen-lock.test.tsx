import { act, cleanup, fireEvent, render, screen } from '@testing-library/react';
import { useState } from 'react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import {
  createBffAuth,
  createSessionWatch,
  createShellQueryClient,
  parseRuntimeConfig,
  ShellProvider,
} from '../src/index.js';

const minute = 60_000;
const start = new Date('2026-12-10T09:00:00Z').getTime();

// What the BFF knows: who signed in last, and when.
let session: { sub: string; at: number } | null;
let lockAfterSeconds: number | undefined;

function Editor() {
  const [text, setText] = useState('');
  return (
    <input
      aria-label="Note"
      value={text}
      onChange={(event) => {
        setText(event.target.value);
      }}
    />
  );
}

const answer = () =>
  session === null
    ? new Response('{}', { status: 401 })
    : new Response(
        JSON.stringify({
          sub: session.sub,
          name: session.sub,
          permissions: [],
          logoutUrl: '/bff/logout?sid=1',
          signedInSecondsAgo: Math.floor((Date.now() - session.at) / 1000),
          lockAfterSeconds,
        }),
      );

const pass = (ms: number) => act(() => vi.advanceTimersByTimeAsync(ms));

async function openPage(isStandaloneIos = false) {
  const open = vi.fn();
  const assign = vi.fn();
  const auth = createBffAuth({ bffBaseUrl: '', fetch: () => Promise.resolve(answer()), assign });
  render(
    <ShellProvider
      config={parseRuntimeConfig({ apiBaseUrl: '/api' })}
      auth={auth}
      queryClient={createShellQueryClient()}
      navigate={() => undefined}
      telemetry={() => undefined}
      sessionWatch={createSessionWatch({
        auth,
        createChannel: () => undefined,
        open,
        isStandaloneIos: () => isStandaloneIos,
      })}
    >
      <Editor />
    </ShellProvider>,
  );
  await pass(0);
  return { open, assign };
}

const note = () => screen.getByLabelText('Note');
const isLocked = () => screen.queryByTestId('screen-lock') !== null;
const type = (value: string) => fireEvent.change(note(), { target: { value } });

async function signIn(sub: string) {
  await pass(20_000);
  session = { sub, at: Date.now() };
  await act(async () => {
    document.dispatchEvent(new Event('visibilitychange'));
    await vi.advanceTimersByTimeAsync(0);
  });
}

describe('The screen lock', () => {
  beforeEach(() => {
    vi.useFakeTimers({ now: start });
    localStorage.clear();
    session = { sub: 'ada', at: start };
    lockAfterSeconds = 600;
  });
  afterEach(() => {
    cleanup();
    vi.useRealTimers();
    vi.restoreAllMocks();
  });

  it('covers the page after the lock time and keeps the unsaved work', async () => {
    await openPage();
    type('draft');

    await pass(10 * minute - 1);
    expect(isLocked()).toBe(false);
    await pass(1);

    expect(screen.getByRole('dialog', { name: 'The screen is locked' })).toHaveAttribute('open');
    expect(note()).toHaveValue('draft');
  });

  it('is off unless the app sets a time', async () => {
    lockAfterSeconds = undefined;
    await openPage();

    await pass(600 * minute);

    expect(isLocked()).toBe(false);
  });

  it('waits for the lock time after the last activity', async () => {
    await openPage();
    await pass(9 * minute);
    fireEvent.keyDown(window);
    await pass(9 * minute);
    expect(isLocked()).toBe(false);

    await pass(minute);

    expect(isLocked()).toBe(true);
  });

  it('counts the activity of another tab', async () => {
    await openPage();
    await pass(9 * minute);
    localStorage.setItem('moderato.lastActivity', String(Date.now()));

    await pass(9 * minute);

    expect(isLocked()).toBe(false);
  });

  it('locks with another tab', async () => {
    await openPage();
    await pass(minute);
    localStorage.setItem('moderato.lockedAt', String(Date.now()));

    act(() => {
      window.dispatchEvent(new StorageEvent('storage', { key: 'moderato.lockedAt' }));
    });

    expect(isLocked()).toBe(true);
  });

  it('stays after a reload, whatever the user touches', async () => {
    await openPage();
    await pass(10 * minute);
    fireEvent.pointerDown(window);
    cleanup();

    await openPage();
    fireEvent.pointerDown(window);
    await pass(minute);

    expect(isLocked()).toBe(true);
  });

  it('locks a page that opens after the lock time', async () => {
    await openPage();
    cleanup();
    await pass(11 * minute);

    await openPage();

    expect(isLocked()).toBe(true);
  });

  it('locks at the first touch when the device slept past the lock time', async () => {
    await openPage();
    vi.setSystemTime(start + 30 * minute);

    act(() => void fireEvent.pointerDown(window));

    expect(isLocked()).toBe(true);
  });

  it('opens when the same user signs in again, with the work as it was', async () => {
    const { open } = await openPage();
    type('draft');
    await pass(10 * minute);

    fireEvent.click(screen.getByTestId('screen-lock-sign-in'));
    await signIn('ada');

    expect(open).toHaveBeenCalledWith('/bff/login?returnUrl=%2Fbff%2Fsigned-in%3Funlock%3Dtrue');
    expect(isLocked()).toBe(false);
    expect(note()).toHaveValue('draft');
    await pass(10 * minute);
    expect(isLocked()).toBe(true);
  });

  it('drops the work when another user signs in', async () => {
    await openPage();
    type('draft');
    await pass(10 * minute);

    await signIn('bob');

    expect(isLocked()).toBe(false);
    expect(note()).toHaveValue('');
  });

  it('stays when the tab comes back without a sign-in', async () => {
    await openPage();
    await pass(10 * minute);

    await act(async () => {
      document.dispatchEvent(new Event('visibilitychange'));
      await vi.advanceTimersByTimeAsync(0);
    });

    expect(isLocked()).toBe(true);
  });

  it('shows no second dialog when the session ends behind it', async () => {
    await openPage();
    await pass(10 * minute);
    session = null;

    await act(async () => {
      document.dispatchEvent(new Event('visibilitychange'));
      await vi.advanceTimersByTimeAsync(0);
    });

    expect(isLocked()).toBe(true);
    expect(screen.queryByTestId('session-expired')).toBeNull();
  });

  it('cannot be closed with Escape', async () => {
    await openPage();
    await pass(10 * minute);
    const dialog = screen.getByTestId<HTMLDialogElement>('screen-lock');

    expect(fireEvent(dialog, new Event('cancel', { cancelable: true }))).toBe(false);
    dialog.close();

    expect(dialog).toHaveAttribute('open');
  });

  it('signs in within the window of an installed iOS app and comes back to the page', async () => {
    const { open, assign } = await openPage(true);
    await pass(10 * minute);

    fireEvent.click(screen.getByTestId('screen-lock-sign-in'));

    expect(assign).toHaveBeenCalledWith(
      `/bff/login?returnUrl=${encodeURIComponent('/bff/signed-in?unlock=true&to=%2F')}`,
    );
    expect(open).not.toHaveBeenCalled();
  });

  it('works without storage, for this tab', async () => {
    vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
      throw new Error('denied');
    });
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new Error('denied');
    });
    await openPage();

    await pass(10 * minute);

    expect(isLocked()).toBe(true);
  });
});
