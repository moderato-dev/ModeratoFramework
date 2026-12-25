import { Link as UiLink } from '@moderato-dev/ui-contracts/components';
import { createBrowserHistory, createRoute, Link } from '@tanstack/react-router';
import { screen } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import {
  createAppRouter,
  createSessionWatch,
  createShellQueryClient,
  parseRuntimeConfig,
  rootRoute,
  startApp,
  type BffAuth,
  type SessionChannel,
} from '../src/index.js';
import { tenantBaseOf } from '../src/tenant-path.js';

describe('The tenant in the path', () => {
  it.each([
    ['/t/{tenant}', '/t/acme/orders', '/t/acme'],
    ['/t/{tenant}', '/t/acme', '/t/acme'],
    ['/org/{tenant}', '/org/acme-2/', '/org/acme-2'],
    ['/{tenant}', '/acme/orders', '/acme'],
    ['/t/{tenant}', '/orders/7', ''],
    ['/t/{tenant}', '/', ''],
    ['/{tenant}', '/', ''],
    ['/t/{tenant}', '/t/', ''],
    [undefined, '/t/acme/orders', ''],
  ])('format %s, path %s: base %j', (format, path, base) => {
    expect(tenantBaseOf(format, path)).toBe(base);
  });

  it.each(['t/{tenant}', '/t', '/t/{tenant}/', '/t-{tenant}', '/{tenant}/{tenant}', 7])(
    'refuses the format %j',
    (tenantPath) => {
      expect(() => parseRuntimeConfig({ apiBaseUrl: '/', tenantPath })).toThrow('tenantPath');
    },
  );
});

describe('startApp in the path of a tenant', () => {
  afterEach(() => {
    vi.unstubAllGlobals();
    window.history.replaceState(null, '', '/');
  });

  it('links, API and BFF stay in that tenant', async () => {
    window.history.replaceState(null, '', '/t/acme/orders');
    const calls: string[] = [];
    vi.stubGlobal(
      'fetch',
      vi.fn((input: Request | string) => {
        const url = typeof input === 'string' ? input : input.url;
        calls.push(url);
        return Promise.resolve(
          url === '/config.json'
            ? Response.json({ apiBaseUrl: 'https://app.example/', tenantPath: '/t/{tenant}' })
            : Response.json({ sub: 'eva', name: 'Eva', permissions: [], logoutUrl: '/x' }),
        );
      }),
    );
    const orders = createRoute({
      getParentRoute: () => rootRoute,
      path: '/orders',
      component: () => (
        <>
          <Link to="/">Home</Link>
          <UiLink to="/users">Users</UiLink>
          <UiLink to="https://example.org/" isExternal>
            Example
          </UiLink>
        </>
      ),
    });
    const queryClient = createShellQueryClient();
    const router = createAppRouter(rootRoute.addChildren([orders]), queryClient, {
      history: createBrowserHistory(),
    });
    const container = document.body.appendChild(document.createElement('div'));

    await startApp({ router, queryClient, container });

    expect(await screen.findByRole('link', { name: 'Home' })).toHaveAttribute('href', '/t/acme/');
    expect(screen.getByRole('link', { name: 'Users' })).toHaveAttribute('href', '/t/acme/users');
    expect(screen.getByRole('link', { name: 'Example' })).toHaveAttribute(
      'href',
      'https://example.org/',
    );
    expect(calls).toContain('/t/acme/bff/user');
  });
});

describe('Signing out in one tenant', () => {
  const channels: ((data: string) => void)[] = [];
  const createChannel = (): SessionChannel => ({
    postMessage: (data) => {
      channels.forEach((listener) => {
        listener(data);
      });
    },
    addEventListener: (_, listener) => {
      channels.push((data) => {
        listener(new MessageEvent('message', { data }));
      });
    },
    close: () => undefined,
  });
  const auth: BffAuth = {
    loadUser: () => Promise.resolve(null),
    login: () => undefined,
    logout: () => undefined,
  };

  it('leaves the tabs of another tenant alone', () => {
    const tab = (tenantBase: string) => {
      const watch = createSessionWatch({ auth, tenantBase, createChannel });
      watch.start();
      return watch;
    };
    const [acme, sameTenant, globex] = [tab('/t/acme'), tab('/t/acme'), tab('/t/globex')];

    acme.announceSignOut();

    expect(sameTenant.isExpired()).toBe(true);
    expect(globex.isExpired()).toBe(false);
  });
});
