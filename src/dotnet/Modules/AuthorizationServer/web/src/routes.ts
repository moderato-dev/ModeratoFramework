import { lazyPage, listDefaults, listSearch, rootRoute } from '@moderato-dev/shell';
import { createRoute, stripSearchParams } from '@tanstack/react-router';
import { z } from 'zod/mini';

const connectionsSearch = listSearch({ filters: { clientId: z.string() } });

export const applicationsRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'applications',
  validateSearch: connectionsSearch,
  search: { middlewares: [stripSearchParams(listDefaults(connectionsSearch))] },
  component: lazyPage(
    () => import('./pages/ApplicationsPage/ApplicationsPage.js'),
    'ApplicationsPage',
  ),
});

export const platformApplicationsRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'platform-applications',
  validateSearch: connectionsSearch,
  search: { middlewares: [stripSearchParams(listDefaults(connectionsSearch))] },
  component: lazyPage(
    () => import('./pages/PlatformApplicationsPage/PlatformApplicationsPage.js'),
    'PlatformApplicationsPage',
  ),
});
