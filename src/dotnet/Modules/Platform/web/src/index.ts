import { defineFeature } from '@moderato-dev/shell';
import { platformPermissions } from './lib/platformPermissions.js';
import { deadLettersRoute } from './routes.js';

export { platformMessages } from './i18n.js';

/** The screen of the platform administrator: `/platform/dead-letters`. Content needs a permission of its own. */
export const platformFeature = defineFeature({
  id: 'platform',
  routes: [deadLettersRoute],
  navigation: [
    {
      label: 'Dead letters',
      labelKey: 'title',
      namespace: 'platform',
      to: '/platform/dead-letters',
      permission: platformPermissions.deadLettersRead,
    },
  ],
});
