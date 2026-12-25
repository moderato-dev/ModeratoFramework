import { createRoute } from '@tanstack/react-router';
import { lazyPage } from '../lazy-page.js';
import type { NotificationTargets } from './notification-targets.js';
import { defineFeature, rootRoute, useRouteParams } from '../routing.js';

const detailRouteWith = (targets: NotificationTargets) => {
  const route = createRoute({
    getParentRoute: () => rootRoute,
    path: 'notifications/$id',
    component: lazyPage(async () => {
      const { NotificationDetail } = await import('./notification-detail.js');
      return {
        NotificationDetailPage: () => (
          <NotificationDetail id={useRouteParams(route).id} targets={targets} />
        ),
      };
    }, 'NotificationDetailPage'),
  });
  return route;
};

/**
 * The route `/notifications/<id>`: a mail or a push opens the app on the notification. List it in the app's features,
 * with the pages of the items and what the actions do.
 */
export const notificationsFeature = (targets: NotificationTargets = {}) =>
  defineFeature({ id: 'notifications', routes: [detailRouteWith(targets)] });
