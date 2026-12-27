import { lazyPage, listSearch, rootRoute, urlState } from '@moderato-dev/shell';
import { createRoute } from '@tanstack/react-router';
import { z } from 'zod/mini';

const connectionsSearch = listSearch({ filters: { clientId: z.string() } });

export const applicationsRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'applications',
  ...urlState(connectionsSearch),
  component: lazyPage(
    () => import('./pages/ApplicationsPage/ApplicationsPage.js'),
    'ApplicationsPage',
  ),
});

export const platformApplicationsRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'platform-applications',
  ...urlState(connectionsSearch),
  component: lazyPage(
    () => import('./pages/PlatformApplicationsPage/PlatformApplicationsPage.js'),
    'PlatformApplicationsPage',
  ),
});
