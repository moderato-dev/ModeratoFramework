import { sortDirectionOf } from '@moderato-dev/api';
import type { ListQuery } from '@moderato-dev/shell';
import {
  getUserAccessQuery,
  getUserPermissionsQuery,
  getUserQuery,
  listAssignableUnitsQuery,
  listUserSessionsQuery,
  searchUsersQuery,
  type UserSort,
} from './api/generated/identity/index.js';
import type { UserFilters } from './lib/userFilters.js';

export const findUsers = (list: ListQuery & UserFilters & { sort: UserSort }) =>
  searchUsersQuery({
    page: list.page,
    pageSize: list.pageSize,
    sort: list.sort,
    direction: sortDirectionOf(list.direction),
    ...(list.q ? { search: list.q } : {}),
    ...(list.status ? { isEnabled: list.status === 'active' } : {}),
    ...(list.role ? { role: list.role } : {}),
    ...(list.lastSignIn ? { lastSignIn: list.lastSignIn } : {}),
  });

/** What the user may do with users, also when only on one unit: their permissions do not tell that. */
export const getUserAccess = getUserAccessQuery;

export const getUser = getUserQuery;

/** The roles of a user, and what they may do because of them. */
export const getUserPermissions = getUserPermissionsQuery;

/** The sign-ins of a user, newest first; `isOpen`: only where they are still signed in. */
export const findUserSessions = (
  userId: string,
  { page, pageSize, isOpen }: Pick<ListQuery, 'page' | 'pageSize'> & { isOpen?: boolean },
) =>
  listUserSessionsQuery(userId, {
    Page: page,
    PageSize: pageSize,
    ...(isOpen === undefined ? {} : { isOpen }),
  });

/** The units on which the signed-in user may give the role. */
export const suggestUnits = (role: string, search: string) =>
  listAssignableUnitsQuery(role, search ? { search } : {});
