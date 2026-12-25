import { defineFeature } from '@moderato-dev/shell';
import { getUserAccess } from './api/generated/identity/index.js';
import { usersPermissions } from './lib/usersPermissions.js';
import { rolesPermissions } from './lib/rolesPermissions.js';
import { accountRoute, newRoleRoute, roleRoute, rolesRoute, userRoute, usersRoute } from './routes.js';

export { identityMessages } from './i18n.js';

/** The users an administrator manages, those of the own tenant or, for an administrator of a unit, of that unit:
 * `/users`, and `/users/<id>?tab=roles` for one of them; and the roles: `/roles`, `/roles/new` and `/roles/<role>` with the permissions as a tree. */
export const identityFeature = defineFeature({
  id: 'identity',
  routes: [usersRoute, userRoute, rolesRoute, newRoleRoute, roleRoute],
  navigation: [
    {
      label: 'Users',
      labelKey: 'title',
      namespace: 'identity',
      to: '/users',
      permission: usersPermissions.read,
      isAllowed: async () => (await getUserAccess()).canRead,
    },
    {
      label: 'Roles',
      labelKey: 'roles.title',
      namespace: 'identity',
      to: '/roles',
      permission: rolesPermissions.read,
    },
  ],
});

/** The own account of every user: `/my-account` (`/account` is the sign-in bundle). Only for an app that has `AddAccountPage` on the server. */
export const accountFeature = defineFeature({
  id: 'identity-account',
  routes: [accountRoute],
  navigation: [
    { label: 'Account', labelKey: 'account.title', namespace: 'identity', to: '/my-account' },
  ],
});
