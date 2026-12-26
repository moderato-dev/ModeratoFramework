import { sortDirectionOf } from '@moderato-dev/api';
import type { ListQuery } from '@moderato-dev/shell';
import {
  getInvitationChoicesQuery,
  getOwnAccountQuery,
  getOwnTwoFactorQuery,
  getUserAccessQuery,
  listInvitationsQuery,
  listOwnPasskeysQuery,
  listOwnSessionsQuery,
  getUserPermissionsQuery,
  getRoleQuery,
  getUserQuery,
  listAssignableUnitsQuery,
  listPermissionsQuery,
  listRolesQuery,
  previewDefaultRoleQuery,
  listUserSessionsQuery,
  searchUsersQuery,
  type UserSort,
} from './api/generated/identity/index.js';
import type { UserFilters } from './lib/userFilters.js';

const suggestionCount = 20;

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

/** The own sign-ins, the last one first: where the user is still signed in, or the ended ones. */
export const listOwnSessions = ({ page, isOpen }: { page: number; isOpen: boolean }) =>
  listOwnSessionsQuery({ Page: page, PageSize: 10, isOpen });

export const getOwnTwoFactor = getOwnTwoFactorQuery;

export const listOwnPasskeys = listOwnPasskeysQuery;

export const getUser = getUserQuery;

/** The roles of a user, and what they may do because of them. */
export const getUserPermissions = getUserPermissionsQuery;

/** Users by name, user name or email address, to choose one. */
export const suggestUsers = (search: string) =>
  searchUsersQuery({
    page: 1,
    pageSize: suggestionCount,
    isEnabled: true,
    ...(search ? { search } : {}),
  });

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

/** The roles of the app: fixed ones, and the own roles when the app switched them on. */
export const findRoles = listRolesQuery;

export const getRole = getRoleQuery;

/** Every permission of the app, and whether the signed-in user holds it. */
export const findPermissions = listPermissionsQuery;

/** How many existing users get a role when it becomes a default role. */
export const previewDefault = previewDefaultRoleQuery;

/** The open and expired invitations, the last one sent first. */
export const findInvitations = ({ page, pageSize }: Pick<ListQuery, 'page' | 'pageSize'>) =>
  listInvitationsQuery({ Page: page, PageSize: pageSize });

/** The roles the signed-in user can invite with. */
export const getInvitationChoices = getInvitationChoicesQuery;
