import { defineFeature, lazyPage, type AccountSection, type AdminPart } from '@moderato-dev/shell';
import { accountPage } from './accountPage.js';
import { usersPermissions } from './lib/usersPermissions.js';
import { rolesPermissions } from './lib/rolesPermissions.js';
import {
  invitationsRoute,
  newRoleRoute,
  roleRoute,
  rolesRoute,
  userRoute,
  usersRoute,
} from './routes.js';

export { accountPage } from './accountPage.js';
export { identityMessages } from './i18n.js';
export { signInRequirementsSettingsSection } from './settings/signInRequirementsSection.js';

/** An admin of one unit has the right there only: their permissions do not tell. */
const canReadUsers = async () => {
  const { getUserAccess } = await import('./api/generated/identity/index.js');
  return (await getUserAccess()).canRead;
};

/** As for the users; the roles have no access endpoint, but their list is refused without the right on this unit. */
const canReadRoles = async () => {
  const { listRoles } = await import('./api/generated/identity/index.js');
  try {
    await listRoles();
    return true;
  } catch {
    return false;
  }
};

/** For `adminArea([...])`: the users of the tenant, or of the unit the admin is in. */
export const usersAdminPart: AdminPart = {
  id: 'users',
  label: 'Users',
  labelKey: 'title',
  namespace: 'identity',
  description: { label: 'The people you manage in this app.', labelKey: 'description' },
  to: '/users',
  permission: usersPermissions.read,
  isAllowed: canReadUsers,
};

/** For `adminArea([...])`: the roles, and with them what a role may do. */
export const rolesAdminPart: AdminPart = {
  id: 'roles',
  label: 'Roles',
  labelKey: 'roles.title',
  namespace: 'identity',
  description: { label: 'The roles of this app.', labelKey: 'roles.description' },
  to: '/roles',
  permission: rolesPermissions.read,
  isAllowed: canReadRoles,
};

/** The users an administrator manages, those of the own tenant or, for an administrator of a unit, of that unit:
 * `/users`, `/users/<id>?tab=roles` for one of them and `/users/invitations`; and the roles: `/roles`, `/roles/new` and `/roles/<role>` with the permissions as a tree. */
export const identityFeature = defineFeature({
  id: 'identity',
  routes: [usersRoute, invitationsRoute, userRoute, rolesRoute, newRoleRoute, roleRoute],
  navigation: [
    {
      label: 'Users',
      labelKey: 'title',
      namespace: 'identity',
      to: '/users',
      permission: usersPermissions.read,
      isAllowed: canReadUsers,
    },
    {
      label: 'Roles',
      labelKey: 'roles.title',
      namespace: 'identity',
      to: '/roles',
      permission: rolesPermissions.read,
      isAllowed: canReadRoles,
    },
  ],
});

/** For `accountPage([...])`, only with `AddTwoFactor` on the server: the user's own second step. */
export const twoFactorSection: AccountSection = {
  id: 'two-factor',
  component: lazyPage(
    () => import('./sections/TwoFactorSection/TwoFactorSection.js'),
    'TwoFactorSection',
  ),
};

/** For `accountPage([...])`, only with `AddPasskeys` on the server: the user's own passkeys. */
export const passkeysSection: AccountSection = {
  id: 'passkeys',
  component: lazyPage(
    () => import('./sections/PasskeysSection/PasskeysSection.js'),
    'PasskeysSection',
  ),
};

/** The own account without sections of other modules: `accountPage([])`. */
export const accountFeature = accountPage([]);
