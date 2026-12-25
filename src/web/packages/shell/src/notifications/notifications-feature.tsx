import { createRoute } from '@tanstack/react-router';
import { defineFeature, rootRoute, useRouteParams } from '../routing.js';
import { NotificationDetail } from './notification-detail.js';

const detailRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'notifications/$id',
  component: function NotificationDetailPage() {
    return <NotificationDetail id={useRouteParams(detailRoute).id} />;
  },
});

/** The route `/notifications/<id>`: a mail or a push opens the app on the notification. List it in `startApp`. */
export const notificationsFeature = () =>
  defineFeature({ id: 'notifications', routes: [detailRoute] });
