import { createI18n } from '@moderato-dev/i18n';
import { testApp } from '@moderato-dev/shell/testing';
import { rootRoute, type Feature, type User } from '@moderato-dev/shell';
import { createRoute } from '@tanstack/react-router';
import type { ReactNode } from 'react';
import { TenantChooser, tenantsFeature, tenantsMessages, TenantSwitcher } from '../src/index.js';

export const acme = {
  tenantId: '0193f000-0000-7000-8000-000000000001',
  slug: 'acme',
  name: 'Acme Events',
  isSuspended: false,
};
export const globex = {
  tenantId: '0193f000-0000-7000-8000-000000000002',
  slug: 'globex',
  name: 'Globex Live',
  isSuspended: true,
};
export const ada = {
  appUserId: '0193f000-0000-7000-8000-00000000000a',
  displayName: 'Ada Lovelace',
  isEnabled: true,
  lastSignInAt: '2026-12-24T09:30:00+00:00',
};

export const allPermissions = [
  'tenants.read',
  'tenants.users.read',
  'tenants.users.disable',
  'tenants.users.enable',
];

const page = (items: readonly unknown[]) =>
  Response.json({ items, page: 1, pageSize: 25, totalItems: items.length, totalPages: 1 });

/** Two tenants and one user, as the API answers; `disable` fails with `refusal` when given. */
export function backend({ refusal }: { refusal?: object } = {}) {
  let isEnabled = true;
  const sent: { url: string; body: unknown }[] = [];
  const fetch = async (request: Request): Promise<Response> => {
    const { pathname } = new URL(request.url);
    const text = await request.text();
    const body = (text ? JSON.parse(text) : {}) as { search?: string; isSuspended?: boolean };
    sent.push({ url: `${request.method} ${pathname}`, body });
    if (pathname === '/api/moderato/tenants') {
      return page(
        [acme, globex].filter(
          (tenant) =>
            tenant.name.toLowerCase().includes((body.search ?? '').toLowerCase()) &&
            (body.isSuspended ?? tenant.isSuspended) === tenant.isSuspended,
        ),
      );
    }
    if (pathname.endsWith('/users')) {
      return page([{ ...ada, isEnabled }]);
    }
    if (pathname.endsWith('able')) {
      if (refusal) {
        return Response.json(refusal, { status: 422 });
      }
      isEnabled = pathname.endsWith('/enable');
      return new Response(null, { status: 204 });
    }
    const tenant = [acme, globex].find(({ tenantId }) => pathname.endsWith(tenantId));
    return tenant
      ? Response.json({ ...tenant, formerSlugs: [], version: 1 })
      : Response.json({ status: 404, title: 'Not Found' }, { status: 404 });
  };
  return { fetch, sent };
}

const home: Feature = {
  id: 'home',
  routes: [
    createRoute({
      getParentRoute: () => rootRoute,
      path: '/',
      component: () => (
        <TenantChooser>
          <p data-testid="start-page">start</p>
        </TenantChooser>
      ),
    }),
  ],
};

const layout = ({ children }: { children: ReactNode }) => (
  <>
    <TenantSwitcher />
    {children}
  </>
);

export async function renderAt(
  path: string,
  {
    user = {},
    fetch = backend().fetch,
  }: {
    user?: Omit<Partial<User>, 'permissions'> & { permissions?: string[] };
    fetch?: (request: Request) => Promise<Response>;
  } = {},
) {
  const i18n = await createI18n({ language: 'en', namespaces: [tenantsMessages] });
  return testApp({
    features: [home, tenantsFeature],
    fetch,
    path,
    i18n,
    layout,
    user: { permissions: allPermissions, ...user },
  });
}
