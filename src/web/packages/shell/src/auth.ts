/**
 * Client of the cookie BFF. No tokens in JavaScript: the BFF holds them and the session cookie
 * (`HttpOnly; Secure; SameSite=Strict`) travels along with same-origin requests.
 *
 * Contract (the BFF implements it; paths relative to `bffBaseUrl`):
 * - `GET /bff/user` with `X-CSRF: 1` → `200 BffUserResponse`, or `401` when there is no session.
 * - `GET /bff/login?returnUrl=<local path>` (full-page navigation) → identity provider → back to `returnUrl`.
 * - Logout: full-page navigation to `logoutUrl` from the user response (it carries the session id,
 *   so a cross-site link cannot sign anyone out), with `returnUrl` appended.
 * - Every API call carries `X-CSRF: 1`; the BFF rejects API calls without it. An API `401` means the
 *   session ended: the shell shows the session-expired dialog (the page and its form stay; sign-in in a new tab, ADR-0047).
 */
export interface BffUserResponse {
  sub: string;
  name: string;
  email?: string;
  tenantId?: string;
  /** Permission names the backend grants this user (partial authorization in the UI; the API enforces). */
  permissions: string[];
  logoutUrl: string;
}

export interface User {
  id: string;
  name: string;
  email: string | undefined;
  tenantId: string | undefined;
  permissions: ReadonlySet<string>;
  logoutUrl: string;
}

export interface BffAuth {
  /** The signed-in user, or `null` without a session. */
  loadUser(signal?: AbortSignal): Promise<User | null>;
  /** Navigates to the BFF login; `returnUrl` defaults to the current location. */
  login(returnUrl?: string): void;
  /** Navigates to the BFF logout of this session. */
  logout(user: User, returnUrl?: string): void;
}

export interface BffAuthOptions {
  bffBaseUrl: string;
  fetch?: typeof fetch;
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
    permissions: new Set(b.permissions),
    logoutUrl: b.logoutUrl,
  };
}

const withParam = (url: string, key: string, value: string) =>
  `${url}${url.includes('?') ? '&' : '?'}${key}=${encodeURIComponent(value)}`;

export function createBffAuth({
  bffBaseUrl,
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
      if (response.status === 401) {
        return null;
      }
      if (!response.ok) {
        throw new BffContractError(`GET /bff/user failed with HTTP ${String(response.status)}.`);
      }
      return toUser(await response.json());
    },
    login(returnUrl = currentLocation()) {
      assign(withParam(`${base}/bff/login`, 'returnUrl', toLocalPath(returnUrl)));
    },
    logout(user, returnUrl = '/') {
      assign(withParam(user.logoutUrl, 'returnUrl', toLocalPath(returnUrl)));
    },
  };
}

/** Whether the user holds every one of the permissions. */
export const hasPermissions = (user: User | null, ...permissions: string[]): boolean =>
  user !== null && permissions.every((p) => user.permissions.has(p));
