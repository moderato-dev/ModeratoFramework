import { createRoute } from '@tanstack/react-router';
import { lazyPage } from '../lazy-page.js';
import { defineFeature, rootRoute, useRouteParams } from '../routing.js';

const detailRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'notifications/$id',
  component: lazyPage(async () => {
    const { NotificationDetail } = await import('./notification-detail.js');
    return {
      NotificationDetailPage: () => <NotificationDetail id={useRouteParams(detailRoute).id} />,
    };
  }, 'NotificationDetailPage'),
});

/** The route `/notifications/<id>`: a mail or a push opens the app on the notification. List it in `startApp`. */
export const notificationsFeature = () =>
  defineFeature({ id: 'notifications', routes: [detailRoute] });
