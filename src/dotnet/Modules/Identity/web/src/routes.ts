import { lazyPage, listDefaults, listSearch, loadFile, rootRoute } from '@moderato-dev/shell';
import { createRoute, stripSearchParams } from '@tanstack/react-router';
import { z } from 'zod/mini';
import { LastSignIn } from './api/generated/identity/index.js';
import { userStatuses } from './lib/userFilters.js';
import { userTabs } from './lib/userTabs.js';

const usersSearch = listSearch(['Name', 'LastSignIn'], {
  sort: 'Name',
  filters: { status: z.enum(userStatuses), role: z.string(), lastSignIn: z.enum(LastSignIn) },
});

const loadQueries = () => loadFile(() => import('./queries.js'));

export const usersRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'users',
  validateSearch: usersSearch,
  search: { middlewares: [stripSearchParams(listDefaults(usersSearch))] },
  loaderDeps: ({ search }) => search,
  loader: async ({ context, deps }) => {
    const { findUsers, getUserAccess } = await loadQueries();
    return Promise.all([
      context.queryClient.query({ ...findUsers(deps), staleTime: 'static' }),
      context.queryClient.query({ ...getUserAccess(), staleTime: 'static' }),
    ]);
  },
  component: lazyPage(() => import('./pages/UsersPage/UsersPage.js'), 'UsersPage'),
});

const invitationsSearch = listSearch({});

export const invitationsRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'users/invitations',
  validateSearch: invitationsSearch,
  search: { middlewares: [stripSearchParams(listDefaults(invitationsSearch))] },
  loaderDeps: ({ search }) => search,
  loader: async ({ context, deps }) => {
    const { findInvitations } = await loadQueries();
    return context.queryClient.query({ ...findInvitations(deps), staleTime: 'static' });
  },
  component: lazyPage(
    () => import('./pages/InvitationsPage/InvitationsPage.js'),
    'InvitationsPage',
  ),
});

const userSearch = listSearch({ filters: { tab: z.enum(userTabs) } });

export const userRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'users/$userId',
  validateSearch: userSearch,
  search: { middlewares: [stripSearchParams(listDefaults(userSearch))] },
  loader: async ({ context, params }) => {
    const { getUser, getUserAccess } = await loadQueries();
    return Promise.all([
      context.queryClient.query({ ...getUser(params.userId), staleTime: 'static' }),
      context.queryClient.query({ ...getUserAccess(), staleTime: 'static' }),
    ]);
  },
  component: lazyPage(() => import('./pages/UserPage/UserPage.js'), 'UserPage'),
});

export const rolesRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'roles',
  loader: async ({ context }) => {
    const { findRoles } = await loadQueries();
    return context.queryClient.query({ ...findRoles(), staleTime: 'static' });
  },
  component: lazyPage(() => import('./pages/RolesPage/RolesPage.js'), 'RolesPage'),
});

export const newRoleRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'roles/new',
  loader: async ({ context }) => {
    const { findPermissions } = await loadQueries();
    return context.queryClient.query({ ...findPermissions(), staleTime: 'static' });
  },
  component: lazyPage(() => import('./pages/RolePage/NewRolePage.js'), 'NewRolePage'),
});

export const roleRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'roles/$role',
  loader: async ({ context, params }) => {
    const { findPermissions, findRoles, getRole } = await loadQueries();
    return Promise.all([
      context.queryClient.query({ ...getRole(params.role), staleTime: 'static' }),
      context.queryClient.query({ ...findRoles(), staleTime: 'static' }),
      context.queryClient.query({ ...findPermissions(), staleTime: 'static' }),
    ]);
  },
  component: lazyPage(() => import('./pages/RolePage/RolePage.js'), 'RolePage'),
});
