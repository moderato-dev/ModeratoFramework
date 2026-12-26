import { lazyPage, type SettingsSection } from '@moderato-dev/shell';

const manageTenant = 'bff.settings.manage-tenant';
const managePlatform = 'bff.settings.manage-platform';

/** For `tenantSettings([...])` or, for every organisation at once, `platformSettings([...])`; only with
 * `LetTenantsRequireMore()` on the server: which roles need a second step. */
export const signInRequirementsSettingsSection: SettingsSection = {
  id: 'sign-in-requirements',
  label: 'Sign-in',
  labelKey: 'signInRequirements.title',
  namespace: 'identity',
  description: {
    label: 'Which roles need a second step',
    labelKey: 'signInRequirements.description',
  },
  permission: (granted) => granted.has(manageTenant) || granted.has(managePlatform),
  component: lazyPage(
    () => import('./SignInRequirementsSection/SignInRequirementsSection.js'),
    'SignInRequirementsSection',
  ),
};
