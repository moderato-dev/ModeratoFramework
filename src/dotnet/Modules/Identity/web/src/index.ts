import { defineFeature } from '@moderato-dev/shell';
import { getUserAccess } from './api/generated/identity/index.js';
import { usersPermissions } from './lib/usersPermissions.js';
import { usersRoute } from './routes.js';

export { identityMessages } from './i18n.js';

/** The users an administrator manages: `/users`, those of the own tenant or, for an administrator of a unit, of that unit. */
export const identityFeature = defineFeature({
  id: 'identity',
  routes: [usersRoute],
  navigation: [
    {
      label: 'Users',
      labelKey: 'title',
      namespace: 'identity',
      to: '/users',
      permission: usersPermissions.read,
      isAllowed: async () => (await getUserAccess()).canRead,
    },
  ],
});
