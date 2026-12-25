import { defineFeature } from '@moderato-dev/shell';
import { getUserAccess } from './api/generated/identity/index.js';
import { usersPermissions } from './lib/usersPermissions.js';
import { userRoute, usersRoute } from './routes.js';

export { identityMessages } from './i18n.js';

/** The users an administrator manages, those of the own tenant or, for an administrator of a unit, of that unit:
 * `/users`, and `/users/<id>?tab=roles` for one of them. */
export const identityFeature = defineFeature({
  id: 'identity',
  routes: [usersRoute, userRoute],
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
