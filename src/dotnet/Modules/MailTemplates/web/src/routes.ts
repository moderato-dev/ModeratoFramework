import { lazyPage, rootRoute } from '@moderato-dev/shell';
import { createRoute } from '@tanstack/react-router';

export const mailTextsRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'mail-templates',
  component: lazyPage(() => import('./pages/MailTextsPage/MailTextsPage.js'), 'MailTextsPage'),
});

export const mailTextRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'mail-templates/$mailType/$language',
  component: lazyPage(() => import('./pages/MailTextPage/MailTextPage.js'), 'MailTextPage'),
});

export const platformMailTextsRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'platform-mail-templates',
  component: lazyPage(
    () => import('./pages/MailTextsPage/PlatformMailTextsPage.js'),
    'PlatformMailTextsPage',
  ),
});

export const platformMailTextRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'platform-mail-templates/$mailType/$language',
  component: lazyPage(
    () => import('./pages/MailTextPage/PlatformMailTextPage.js'),
    'PlatformMailTextPage',
  ),
});
