import { ApiProblem } from '@moderato-dev/api';

const msPerSecond = 1000;
const httpUnauthorized = 401;

/**
 * The body of `GET /bff/user`; 401 without a session. No tokens in JavaScript: the BFF holds them. Log out with a
 * full-page navigation to `logoutUrl` (it carries the session id) with `returnUrl` appended.
 */
export interface BffUserResponse {
  sub: string;
  name: string;
  email?: string;
  /** The tenant's id, a GUID: a key, never shown. */
  tenantId?: string;
  /** The tenant's readable name (`acme`), to show. */
  tenantSlug?: string;
  /** Permission names the backend grants this user (partial authorization in the UI; the API enforces). */
  permissions: string[];
  logoutUrl: string;
  /** The app needs a tenant and this user has none: a user of the platform, or without permissions one who belongs to no organisation yet. */
  isTenantMissing?: boolean;
  /** Seconds since the sign-in. */
  signedInSecondsAgo?: number;
  /** Seconds without activity before the screen locks; absent: never. */
  lockAfterSeconds?: number;
  /** The language the user chose in the account; left out: the browser's. */
  language?: string;
}

export interface User {
  id: string;
  name: string;
  email: string | undefined;
  /** A GUID: a key, never shown. */
  tenantId: string | undefined;
  /** The tenant's readable name (`acme`), to show. */
  tenantSlug: string | undefined;
  permissions: ReadonlySet<string>;
  logoutUrl: string;
  isTenantMissing?: boolean;
  /** When the user signed in, by the clock of this browser (milliseconds): opens a screen that locked before it. */
  signedInAt?: number;
  /** Seconds without activity before the screen locks; absent: never. */
  lockAfterSeconds?: number;
  /** The language the user chose; absent: the app keeps the browser's. */
  language?: string;
}

export interface BffAuth {
  /** The signed-in user, or `null` without a session. */
  loadUser(signal?: AbortSignal): Promise<User | null>;
  /** Navigates to the BFF login; `returnUrl` defaults to the current location, `scheme` to the choice of the user. */
  login(returnUrl?: string, scheme?: string): void;
  /** Navigates to the BFF logout of this session. */
  logout(user: User, returnUrl?: string): void;
}

export interface BffAuthOptions {
  bffBaseUrl: string;
  fetch?: typeof fetch;
  /** Where a logout returns to; default `/`. */
  homeUrl?: string;
  /** Full-page navigation; default `location.assign`. */
  assign?: (url: string) => void;
  /** Current location (path + search + hash); default from `window.location`. */
  currentLocation?: () => string;
}

export class BffContractError extends Error {
  override readonly name = 'BffContractError';
}

const toLocalPath = (url: string): string =>
  url.startsWith('/') && !url.startsWith('//') ? url : '/';

function toUser(body: unknown): User {
  const b = body as Partial<BffUserResponse> | null;
  if (
    !b ||
    typeof b.sub !== 'string' ||
    typeof b.name !== 'string' ||
    !Array.isArray(b.permissions) ||
    typeof b.logoutUrl !== 'string'
  ) {
    throw new BffContractError(
      'GET /bff/user must return { sub, name, permissions[], logoutUrl }.',
    );
  }
  return {
    id: b.sub,
    name: b.name,
    email: b.email,
    tenantId: b.tenantId,
    tenantSlug: b.tenantSlug,
    permissions: new Set(b.permissions),
    logoutUrl: b.logoutUrl,
    ...(b.isTenantMissing === true ? { isTenantMissing: true } : {}),
    ...(typeof b.signedInSecondsAgo === 'number'
      ? { signedInAt: Date.now() - b.signedInSecondsAgo * msPerSecond }
      : {}),
    ...(typeof b.lockAfterSeconds === 'number' ? { lockAfterSeconds: b.lockAfterSeconds } : {}),
    ...(typeof b.language === 'string' && b.language ? { language: b.language } : {}),
  };
}

const withParam = (url: string, key: string, value: string) =>
  `${url}${url.includes('?') ? '&' : '?'}${key}=${encodeURIComponent(value)}`;

export function createBffAuth({
  bffBaseUrl,
  homeUrl = '/',
  fetch: fetchImpl = (...a) => fetch(...a),
  assign = (url) => {
    window.location.assign(url);
  },
  currentLocation = () =>
    `${window.location.pathname}${window.location.search}${window.location.hash}`,
}: BffAuthOptions): BffAuth {
  const base = bffBaseUrl.replace(/\/$/, '');
  return {
    async loadUser(signal) {
      const response = await fetchImpl(`${base}/bff/user`, {
        headers: { 'X-CSRF': '1', accept: 'application/json' },
        credentials: 'include',
        cache: 'no-store',
        ...(signal ? { signal } : {}),
      });
      if (response.status === httpUnauthorized) {
        return null;
      }
      if (!response.ok) {
        const body: unknown = await response.json().catch(() => undefined);
        throw ApiProblem.from(response.status, body, response);
      }
      return toUser(await response.json());
    },
    login(returnUrl = currentLocation(), scheme) {
      const url = withParam(`${base}/bff/login`, 'returnUrl', toLocalPath(returnUrl));
      assign(scheme ? withParam(url, 'scheme', scheme) : url);
    },
    logout(user, returnUrl = homeUrl) {
      assign(withParam(user.logoutUrl, 'returnUrl', toLocalPath(returnUrl)));
    },
  };
}

/** Whether the user holds every one of the permissions. */
export const hasPermissions = (user: User | null, ...permissions: string[]): boolean =>
  user !== null && permissions.every((p) => user.permissions.has(p));
