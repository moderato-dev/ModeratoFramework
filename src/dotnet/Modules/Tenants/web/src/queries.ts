import { sortDirectionOf } from '@moderato-dev/api';
import type { ListQuery } from '@moderato-dev/shell';
import {
  getTenantQuery,
  searchTenantsQuery,
  searchTenantUsersQuery,
  type UserSort,
} from './api/generated/tenants/index.js';

export const tenantStatuses = ['active', 'suspended'] as const;
export type TenantStatus = (typeof tenantStatuses)[number];

export const userStatuses = ['active', 'blocked'] as const;
export type UserStatus = (typeof userStatuses)[number];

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

export const findTenantUsers = (
  tenantId: string,
  list: ListQuery & { sort: UserSort; status?: UserStatus | undefined },
) =>
  searchTenantUsersQuery(tenantId, {
    page: list.page,
    pageSize: list.pageSize,
    sort: list.sort,
    direction: sortDirectionOf(list.direction),
    ...(list.q ? { search: list.q } : {}),
    ...(list.status ? { isEnabled: list.status === 'active' } : {}),
  });

export const getTenant = getTenantQuery;
