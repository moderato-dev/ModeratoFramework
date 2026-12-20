import { defineFeature } from '@moderato-dev/shell';
import { catalogDetailRoute, catalogListRoute } from './routes.js';

export { catalogMessages } from './i18n.js';
export { catalogQueries } from './api/index.js';

/** Public list of the performances on sale and their price lists. */
export const catalogFeature = defineFeature({
  id: 'catalog',
  routes: [catalogListRoute, catalogDetailRoute],
  navigation: [{ label: 'Performances', to: '/catalog', permission: 'catalog.read' }],
});
