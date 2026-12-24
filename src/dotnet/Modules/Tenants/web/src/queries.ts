import type { ListQuery } from '@moderato-dev/shell';
import {
  getTenantQuery,
  searchTenantsQuery,
  searchTenantUsersQuery,
} from './api/generated/tenants/index.js';

export const tenantStatuses = ['active', 'suspended'] as const;
export type TenantStatus = (typeof tenantStatuses)[number];

/** The number of tenants in the chooser and the switcher: more are found by searching. */
const shortListSize = 10;

export const findTenants = (list: ListQuery & { status?: TenantStatus | undefined }) =>
  searchTenantsQuery({
    page: list.page,
    pageSize: list.pageSize,
    ...(list.q ? { search: list.q } : {}),
    ...(list.status ? { isSuspended: list.status === 'suspended' } : {}),
  });

export const suggestTenants = (search: string) =>
  searchTenantsQuery({ page: 1, pageSize: shortListSize, ...(search ? { search } : {}) });

export const findTenantUsers = (tenantId: string, list: ListQuery) =>
  searchTenantUsersQuery(tenantId, {
    page: list.page,
    pageSize: list.pageSize,
    ...(list.q ? { search: list.q } : {}),
  });

export const getTenant = getTenantQuery;
