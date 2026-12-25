import { describe, expect, it, vi } from 'vitest';
import { BffContractError, createBffAuth, hasPermissions } from '../src/auth.js';

const userBody = {
  sub: 'u1',
  name: 'Ada',
  permissions: ['accounts.read'],
  logoutUrl: '/bff/logout?sid=abc',
};

function setup(response: Response) {
  const fetch = vi.fn<typeof globalThis.fetch>(() => Promise.resolve(response));
  const assign = vi.fn<(url: string) => void>();
  const auth = createBffAuth({
    bffBaseUrl: 'https://app.example/',
    fetch,
    assign,
    currentLocation: () => '/accounts?page=2',
  });
  return { auth, fetch, assign };
}

describe('The BFF auth client', () => {
  it('asks the BFF for the user with the CSRF header and the cookie', async () => {
    const { auth, fetch } = setup(Response.json(userBody));
    const user = await auth.loadUser();
    expect(user).toMatchObject({ id: 'u1', name: 'Ada', logoutUrl: '/bff/logout?sid=abc' });
    expect(user?.permissions.has('accounts.read')).toBe(true);
    expect(fetch.mock.calls[0]?.[0]).toBe('https://app.example/bff/user');
    expect(fetch.mock.calls[0]?.[1]).toMatchObject({
      credentials: 'include',
      headers: { 'X-CSRF': '1' },
    });
  });

  it('treats 401 as no session', async () => {
    const { auth } = setup(new Response(null, { status: 401 }));
    await expect(auth.loadUser()).resolves.toBeNull();
  });

  it('reports a BFF that breaks the contract', async () => {
    await expect(setup(Response.json({ name: 'Ada' })).auth.loadUser()).rejects.toThrow(
      BffContractError,
    );
  });

  it('reports an answer that is no user as a problem, with when to try again', async () => {
    await expect(setup(new Response(null, { status: 500 })).auth.loadUser()).rejects.toMatchObject({
      kind: 'server',
      status: 500,
    });
    const limited = Response.json(
      { status: 429, title: 'Too Many Requests' },
      { status: 429, headers: { 'Retry-After': '42' } },
    );
    await expect(setup(limited).auth.loadUser()).rejects.toMatchObject({
      isRateLimited: true,
      retryAfterSeconds: 42,
    });
  });

  it('logs in with the current location as return url', () => {
    const { auth, assign } = setup(Response.json(userBody));
    auth.login();
    expect(assign).toHaveBeenCalledWith(
      'https://app.example/bff/login?returnUrl=%2Faccounts%3Fpage%3D2',
    );
  });

  it('never returns to another site after login', () => {
    const { auth, assign } = setup(Response.json(userBody));
    auth.login('https://evil.example/');
    auth.login('//evil.example/');
    expect(assign.mock.calls.map(([url]) => url)).toEqual([
      'https://app.example/bff/login?returnUrl=%2F',
      'https://app.example/bff/login?returnUrl=%2F',
    ]);
  });

  it('logs out through the session-bound logout url', async () => {
    const { auth, assign } = setup(Response.json(userBody));
    const user = await auth.loadUser();
    auth.logout(user!, '/goodbye');
    expect(assign).toHaveBeenCalledWith('/bff/logout?sid=abc&returnUrl=%2Fgoodbye');
  });

  it('checks permissions', async () => {
    const user = await setup(Response.json(userBody)).auth.loadUser();
    expect(hasPermissions(user, 'accounts.read')).toBe(true);
    expect(hasPermissions(user, 'accounts.read', 'accounts.close')).toBe(false);
    expect(hasPermissions(null, 'accounts.read')).toBe(false);
  });
});
