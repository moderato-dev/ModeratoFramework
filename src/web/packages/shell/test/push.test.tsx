import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { createRoute } from '@tanstack/react-router';
import { PushToggle } from '../src/index.js';
import { defineFeature, rootRoute } from '../src/routing.js';
import { testApp } from '../src/testing.js';

const subscription = {
  toJSON: () => ({ endpoint: 'https://push.example/a', keys: { p256dh: 'BKey', auth: 'secret' } }),
};

function browser({ permission = 'granted', subscribed = false } = {}) {
  const subscribe = vi.fn(() => Promise.resolve(subscription));
  const registration = {
    pushManager: {
      subscribe,
      getSubscription: () => Promise.resolve(subscribed ? subscription : null),
    },
  };
  vi.stubGlobal('PushManager', function PushManager() {});
  vi.stubGlobal('Notification', {
    permission: 'default',
    requestPermission: () => Promise.resolve(permission),
  });
  Object.defineProperty(navigator, 'serviceWorker', {
    configurable: true,
    value: {
      register: vi.fn(() => Promise.resolve(registration)),
      ready: Promise.resolve(registration),
      getRegistration: () => Promise.resolve(registration),
    },
  });
  return { subscribe };
}

const home = createRoute({ getParentRoute: () => rootRoute, path: '/', component: PushToggle });
const feature = defineFeature({ id: 'push-test', routes: [home] });

function show(failDevices = { value: false }) {
  const calls: { method: string; path: string; body: string }[] = [];
  const fetch = async (request: Request) => {
    const url = new URL(request.url);
    calls.push({ method: request.method, path: url.pathname, body: await request.text() });
    if (failDevices.value && url.pathname.endsWith('/devices')) {
      return new Response(null, { status: 500 });
    }
    return url.pathname.endsWith('/key')
      ? Response.json({ publicKey: 'BAII' })
      : new Response(null, { status: 204 });
  };
  const view = render(testApp({ features: [feature], fetch, user: { permissions: [] } }).element);
  return Object.assign(calls, { unmount: view.unmount });
}

afterEach(() => {
  vi.unstubAllGlobals();
  Reflect.deleteProperty(navigator, 'serviceWorker');
});

describe('The push toggle', () => {
  it('shows nothing where the browser cannot receive push', async () => {
    show();
    await waitFor(() => {
      expect(screen.queryByTestId('push-toggle')).toBeNull();
    });
  });

  it('subscribes with the key of the server and saves the subscription once the user allows it', async () => {
    const { subscribe } = browser();
    const calls = show();

    await userEvent.click(await screen.findByTestId('push-enable'));

    expect(await screen.findByTestId('push-state')).toHaveTextContent(/on for this browser/i);
    expect(subscribe).toHaveBeenCalledWith(
      expect.objectContaining({
        userVisibleOnly: true,
        applicationServerKey: new Uint8Array([4, 2, 8]),
      }),
    );
    expect(calls.at(-1)).toEqual({
      method: 'PUT',
      path: '/api/notifications/push/devices',
      body: JSON.stringify({ endpoint: 'https://push.example/a', p256dh: 'BKey', auth: 'secret' }),
    });
  });

  it('saves nothing when the user refuses the permission', async () => {
    const { subscribe } = browser({ permission: 'denied' });
    const calls = show();

    await userEvent.click(await screen.findByTestId('push-enable'));

    expect(await screen.findByTestId('push-state')).toHaveTextContent(/blocked/i);
    expect(subscribe).not.toHaveBeenCalled();
    expect([...calls]).toEqual([]);
  });

  it('saves a subscription of the browser again for the signed-in user before it shows on', async () => {
    browser({ subscribed: true });
    const calls = show();

    expect(await screen.findByTestId('push-state')).toHaveTextContent(/on for this browser/i);
    expect([...calls]).toEqual([
      {
        method: 'PUT',
        path: '/api/notifications/push/devices',
        body: JSON.stringify({
          endpoint: 'https://push.example/a',
          p256dh: 'BKey',
          auth: 'secret',
        }),
      },
    ]);
  });

  it('keeps the enable button when the server did not save the device of an existing subscription', async () => {
    browser({ subscribed: true });
    const fail = { value: true };
    const first = show(fail);
    await waitFor(() => {
      expect(first.length).toBeGreaterThan(0);
    });
    expect(screen.queryByTestId('push-state')).toBeNull();
    expect(await screen.findByTestId('push-enable')).toBeInTheDocument();

    first.unmount();
    fail.value = false;
    show(fail);
    expect(await screen.findByTestId('push-state')).toHaveTextContent(/on for this browser/i);
  });

  it('keeps the enable button when the user closes the permission prompt', async () => {
    const { subscribe } = browser({ permission: 'default' });
    show();

    await userEvent.click(await screen.findByTestId('push-enable'));

    await waitFor(() => {
      expect(screen.getByTestId('push-enable')).not.toHaveAttribute('data-pending');
    });
    expect(screen.queryByTestId('push-state')).toBeNull();
    expect(subscribe).not.toHaveBeenCalled();
  });
});
