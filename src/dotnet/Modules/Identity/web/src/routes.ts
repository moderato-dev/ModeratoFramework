import { lazyPage, listDefaults, listSearch, rootRoute } from '@moderato-dev/shell';
import { createRoute, stripSearchParams } from '@tanstack/react-router';
import { z } from 'zod/mini';
import { LastSignIn } from './api/generated/identity/index.js';
import { userStatuses } from './lib/userFilters.js';
import { userTabs } from './lib/userTabs.js';
import { findUsers, getUser, getUserAccess } from './queries.js';

const usersSearch = listSearch(['Name', 'LastSignIn'], {
  sort: 'Name',
  filters: { status: z.enum(userStatuses), role: z.string(), lastSignIn: z.enum(LastSignIn) },
});

export const usersRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'users',
  validateSearch: usersSearch,
  search: { middlewares: [stripSearchParams(listDefaults(usersSearch))] },
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps }) =>
    Promise.all([
      context.queryClient.query({ ...findUsers(deps), staleTime: 'static' }),
      context.queryClient.query({ ...getUserAccess(), staleTime: 'static' }),
    ]),
  component: lazyPage(() => import('./pages/UsersPage/UsersPage.js'), 'UsersPage'),
});

const userSearch = listSearch({ filters: { tab: z.enum(userTabs) } });

export const userRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'users/$userId',
  validateSearch: userSearch,
  search: { middlewares: [stripSearchParams(listDefaults(userSearch))] },
  loader: ({ context, params }) =>
    Promise.all([
      context.queryClient.query({ ...getUser(params.userId), staleTime: 'static' }),
      context.queryClient.query({ ...getUserAccess(), staleTime: 'static' }),
    ]),
  component: lazyPage(() => import('./pages/UserPage/UserPage.js'), 'UserPage'),
});
