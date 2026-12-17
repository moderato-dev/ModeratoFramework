import { defineFeature } from '@moderato-dev/shell';
import { demoDetailRoute, demoListRoute } from './routes.js';

export { demoMessages } from './i18n.js';
export { demoQueries } from './api/index.js';

/** Mount in the app: `rootRoute.addChildren(routesOf([demoFeature, …]))`. */
export const demoFeature = defineFeature({
  id: 'demo',
  routes: [demoListRoute, demoDetailRoute],
  navigation: [{ label: 'Demo', to: '/demo', permission: 'demo.read' }],
});
