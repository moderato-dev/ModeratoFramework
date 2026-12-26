import { lazyPage, rootRoute } from '@moderato-dev/shell';
import { createRoute } from '@tanstack/react-router';

export const templateTextsRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'notification-templates',
  component: lazyPage(
    () => import('./pages/TemplateTextsPage/TemplateTextsPage.js'),
    'TemplateTextsPage',
  ),
});

export const templateTextRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'notification-templates/$typeKey/$channel/$language',
  component: lazyPage(
    () => import('./pages/TemplateTextPage/TemplateTextPage.js'),
    'TemplateTextPage',
  ),
});

export const platformTemplateTextsRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'platform-notification-templates',
  component: lazyPage(
    () => import('./pages/TemplateTextsPage/PlatformTemplateTextsPage.js'),
    'PlatformTemplateTextsPage',
  ),
});

export const platformTemplateTextRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'platform-notification-templates/$typeKey/$channel/$language',
  component: lazyPage(
    () => import('./pages/TemplateTextPage/PlatformTemplateTextPage.js'),
    'PlatformTemplateTextPage',
  ),
});
