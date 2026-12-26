import type {
  UserPermissionsResponse,
  UserResponse,
  UserSessionItem,
} from '../src/api/generated/identity/index.js';
import { ada, fullAccess } from './app.js';

export const localAda: UserResponse = {
  ...ada,
  userName: 'ada',
  email: 'ada@example.com',
  isOwnAccount: false,
  isExternal: false,
  hasPassword: true,
  hasOneTimePassword: false,
  hasTwoFactor: false,
  logins: [],
};
export const externalAda: UserResponse = {
  ...localAda,
  userName: null,
  isExternal: true,
  hasPassword: false,
  logins: [
    {
      loginId: 'l1',
      scheme: 'oidc',
      issuer: 'https://idp.example.com',
      displayName: 'Company account',
    },
  ],
};

export const otherUser: UserResponse = {
  ...localAda,
  appUserId: '0193f000-0000-7000-8000-0000000000c2',
  displayName: 'Ada L.',
};

export const antwerp = '0193f000-0000-7000-8000-0000000000a1';
const role = {
  isDefault: false,
  isDisabled: false,
  isExternal: false,
  canRemove: true,
};
export const ownRoles: UserPermissionsResponse = {
  hasExternalRoles: false,
  roles: [
    { ...role, role: 'reader', name: 'Reader', isDefault: true },
    { ...role, role: 'teller', name: 'Teller', unitId: antwerp, unitName: 'Antwerp' },
  ],
  assignableRoles: [
    { role: 'auditor', name: 'Auditor', isAssignable: true, isAssignableToUnits: false },
    { role: 'teller', name: 'Teller', isAssignable: false, isAssignableToUnits: true },
  ],
  permissions: [
    {
      permission: 'accounts.read',
      sources: [
        { role: 'reader', roleName: 'Reader', isExternal: false },
        {
          role: 'teller',
          roleName: 'Teller',
          unitId: antwerp,
          unitName: 'Antwerp',
          isExternal: false,
        },
      ],
    },
  ],
};
export const externalRoles: UserPermissionsResponse = {
  hasExternalRoles: true,
  lastSignInAt: '2026-12-24T09:30:00+00:00',
  rolesSyncedAt: '2026-12-25T07:15:00+00:00',
  roles: [{ ...role, role: 'admin', name: 'Admin', isExternal: true, canRemove: false }],
  assignableRoles: [],
  permissions: [
    {
      permission: 'accounts.read',
      sources: [{ role: 'admin', roleName: 'Admin', isExternal: true }],
    },
  ],
};

export const openSession: UserSessionItem = {
  userSessionId: '0193f000-0000-7000-8000-0000000000b1',
  scheme: 'oidc',
  signedInAt: '2026-12-24T09:30:00+00:00',
  lastSeenAt: '2026-12-24T10:00:00+00:00',
  isOpen: true,
  isCurrent: false,
  userAgent:
    'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Safari/537.36',
  ipAddress: '203.0.113.7',
};
const endedSession: UserSessionItem = {
  ...openSession,
  userSessionId: '0193f000-0000-7000-8000-0000000000b2',
  isOpen: false,
  userAgent: null,
  ipAddress: null,
};

interface UserBackendOptions {
  user?: UserResponse;
  access?: typeof fullAccess;
  roles?: UserPermissionsResponse;
  /** The answer to every change, when it is refused. */
  refusal?: { status: number; code: string; detail: string };
}

/** One user, as the API answers; `changes` holds every write as `METHOD path body`. */
export function userBackend({
  user = localAda,
  access = fullAccess,
  roles = ownRoles,
  refusal,
}: UserBackendOptions = {}) {
  const changes: string[] = [];
  const sessionQueries: string[] = [];
  const fetch = async (request: Request): Promise<Response> => {
    const { pathname, search, searchParams } = new URL(request.url);
    const path = pathname.replace(/^.*\/identity/, '').replace(user.appUserId, 'ada');
    if (request.method === 'QUERY') {
      const items = [user, otherUser];
      return Response.json({ items, page: 1, pageSize: 20, totalItems: items.length });
    }
    if (request.method !== 'GET') {
      changes.push(`${request.method} ${path}${search} ${await request.text()}`.trim());
      if (refusal) {
        const headers = { 'Content-Type': 'application/problem+json' };
        return new Response(JSON.stringify(refusal), { status: refusal.status, headers });
      }
      return path.endsWith('/one-time-password')
        ? Response.json({ password: 'Kx7-mPq2-Rt9w' })
        : new Response(null, { status: 204 });
    }
    if (path === '/users/access') {
      return Response.json(access);
    }
    if (path === '/users/ada/permissions') {
      return Response.json(roles);
    }
    if (path === '/users/ada/sessions') {
      sessionQueries.push(search);
      const items = searchParams.has('isOpen') ? [openSession] : [openSession, endedSession];
      return Response.json({ items, page: 1, pageSize: 25, totalItems: items.length });
    }
    if (path === '/roles/teller/units') {
      return Response.json({
        items: [{ unitId: antwerp, name: 'Antwerp', above: ['North'] }],
        hasMore: false,
      });
    }
    return Response.json(user);
  };
  return { fetch, changes, sessionQueries };
}
