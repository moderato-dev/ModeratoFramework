import { createI18n } from '@moderato-dev/i18n';
import { AccountSections, rootRoute, tenantSettings } from '@moderato-dev/shell';
import { testApp } from '@moderato-dev/shell/testing';
import { createRoute } from '@tanstack/react-router';
import {
  applicationsFeature,
  applicationsMessages,
  connectedApplicationsSection,
  mcpClientsSettingsSection,
  personalKeysSection,
  platformApplicationsFeature,
} from '../src/index.js';

const app = { setIn: 'App', lockedBy: null };
const assistant = 'https://assistant.example/client.json';

export const settings = {
  policy: 'VerifiedOnly',
  policyOrigin: app,
  verifiedClients: [assistant],
  verifiedClientsOrigin: { setIn: 'Tenant', lockedBy: null },
  namedClients: [] as string[],
  namedClientsOrigin: app,
};

export const connections = [
  {
    connectionId: 'c1',
    userId: 'u1',
    userName: 'Ada',
    clientId: assistant,
    displayName: 'Assistant',
    isVerified: true,
    permissionGroups: ['read', 'propose'],
    tenantName: 'Acme',
    connectedAt: '2026-12-01T10:00:00Z',
  },
  {
    connectionId: 'c2',
    userId: 'u2',
    userName: null,
    clientId: 'mcp-1234',
    displayName: 'Lookalike',
    isVerified: false,
    permissionGroups: ['read'],
    tenantName: 'Acme',
    connectedAt: '2026-12-01T09:00:00Z',
  },
];

export const applications = connections.map((item) => ({
  clientId: item.clientId,
  displayName: item.displayName,
  isVerified: item.isVerified,
  kind: 'McpClient',
  connections: 1,
}));

export const key = {
  personalKeyId: 'k1',
  userId: 'u1',
  userName: 'Ada',
  name: 'Factory',
  prefix: 'mod_pk_ab',
  permissionGroups: ['read'],
  tenantNames: ['Acme'],
  unitNames: [] as string[],
  expiresAt: '2027-12-01T10:00:00Z',
  lastUsedAt: null,
};

export interface Call {
  method: string;
  path: string;
  search: string;
  body: unknown;
}

const pageOf = (items: unknown[]) =>
  Response.json({ items, page: 1, pageSize: 25, totalItems: items.length, totalPages: 1 });

/** The API with two pages in the list at `path`; a change ends the only item of page 2. */
export function backendWithTwoPages(path: string, items: unknown[]) {
  const { fetch: rest } = backend();
  let totalPages = 2;
  return async (request: Request): Promise<Response> => {
    const url = new URL(request.url);
    if (request.method !== 'GET') {
      totalPages = 1;
    } else if (url.pathname.endsWith(path)) {
      const page = Number(url.searchParams.get('Page'));
      const pageSize = Number(url.searchParams.get('PageSize'));
      return Response.json({
        items: page > totalPages ? [] : [items[page - 1]],
        page,
        pageSize,
        totalItems: totalPages === 2 ? pageSize + 1 : pageSize,
        totalPages,
      });
    }
    return rest(request);
  };
}

/** The API with two connections, one key and settings; ending or saving `refused` answers a problem. */
export function backend({ keys = [key], isRefused = false } = {}) {
  const calls: Call[] = [];
  const fetch = async (request: Request): Promise<Response> => {
    const { pathname, search } = new URL(request.url);
    const path = pathname.replace('/api/moderato/authorization-server', '');
    const text = request.method === 'GET' ? '' : await request.text();
    calls.push({
      method: request.method,
      path,
      search,
      body: text ? (JSON.parse(text) as unknown) : null,
    });
    if (request.method === 'POST' && path.startsWith('/account/personal-keys')) {
      return Response.json({
        personalKeyId: 'k9',
        name: 'Copy',
        secret: 'mod_pk_secret',
        expiresAt: '2027-03-01T10:00:00Z',
      });
    }
    if (request.method !== 'GET') {
      return isRefused
        ? Response.json(
            { type: 'about:blank', title: 'Conflict', status: 409 },
            { status: 409, headers: { 'Content-Type': 'application/problem+json' } },
          )
        : path.endsWith('/end')
          ? Response.json({ ended: 1 })
          : new Response(null, { status: 204 });
    }
    if (path.endsWith('/personal-keys/options')) {
      return Response.json({
        permissionGroups: ['read', 'propose'],
        maximumLifetimeDays: 365,
        units: [{ unitId: 'u-core', name: 'Core' }],
      });
    }
    if (path.endsWith('/applications')) {
      return pageOf(applications);
    }
    if (path.endsWith('/settings/mcp-clients')) {
      return Response.json(settings);
    }
    return pageOf(path.endsWith('/personal-keys') ? keys : connections);
  };
  const changes = () => calls.filter(({ method }) => method !== 'GET');
  return { fetch, calls, changes };
}

const account = {
  id: 'account',
  routes: [
    createRoute({
      getParentRoute: () => rootRoute,
      path: 'my-account',
      component: () => (
        <AccountSections sections={[connectedApplicationsSection, personalKeysSection]} />
      ),
    }),
  ],
};

export const allPermissions = [
  'authorization-server.connections.read',
  'authorization-server.connections.end',
  'authorization-server.connections.read-platform',
  'authorization-server.connections.end-platform',
  'authorization-server.settings.manage-tenant',
  'authorization-server.settings.manage-platform',
];

export async function renderAt(
  path: string,
  {
    fetch = backend().fetch,
    permissions = allPermissions,
  }: { fetch?: (request: Request) => Promise<Response>; permissions?: string[] } = {},
) {
  const i18n = await createI18n({ language: 'en', namespaces: [applicationsMessages] });
  return testApp({
    features: [
      applicationsFeature,
      platformApplicationsFeature,
      tenantSettings([mcpClientsSettingsSection]),
      account,
    ],
    fetch,
    path,
    i18n,
    user: { permissions },
  });
}
