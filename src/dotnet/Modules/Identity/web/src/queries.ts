import { sortDirectionOf } from '@moderato-dev/api';
import type { ListQuery } from '@moderato-dev/shell';
import {
  getOwnAccountQuery,
  getUserAccessQuery,
  listOwnSessionsQuery,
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

/** The profile, avatar, logins and password rules of the signed-in user. */
export const getOwnAccount = getOwnAccountQuery;

/** The own sign-ins, the last one first. */
export const listOwnSessions = () => listOwnSessionsQuery({ Page: 1, PageSize: 10 });
