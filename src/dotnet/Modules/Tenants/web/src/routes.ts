import { lazyPage, listDefaults, listSearch, loadFile, rootRoute } from '@moderato-dev/shell';
import { createRoute, stripSearchParams } from '@tanstack/react-router';
import { z } from 'zod/mini';
import { tenantStatuses, userStatuses } from './lib/tenantFilters.js';

const tenantsSearch = listSearch({ filters: { status: z.enum(tenantStatuses) } });
const usersSearch = listSearch(['Name', 'LastSignIn'], {
  sort: 'Name',
  filters: { status: z.enum(userStatuses) },
});

export const tenantsRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'tenants',
  validateSearch: tenantsSearch,
  search: { middlewares: [stripSearchParams(listDefaults(tenantsSearch))] },
  loaderDeps: ({ search }) => search,
  loader: async ({ context, deps }) => {
    const { findTenants } = await loadFile(() => import('./queries.js'));
    return context.queryClient.query({ ...findTenants(deps), staleTime: 'static' });
  },
  component: lazyPage(() => import('./pages/TenantsPage/TenantsPage.js'), 'TenantsPage'),
});

export const tenantRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'tenants/$tenantId',
  validateSearch: usersSearch,
  search: { middlewares: [stripSearchParams(listDefaults(usersSearch))] },
  loader: async ({ context, params }) => {
    const { getTenant } = await loadFile(() => import('./queries.js'));
    return context.queryClient.query({ ...getTenant(params.tenantId), staleTime: 'static' });
  },
  component: lazyPage(() => import('./pages/TenantPage/TenantPage.js'), 'TenantPage'),
});
