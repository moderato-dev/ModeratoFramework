import { lazyPage, type SettingsSection } from '@moderato-dev/shell';
import { tenantsPermissions } from '../lib/tenantsPermissions.js';

/** For `tenantSettings([...])`: the name and the contact of the own organisation, for its admins. */
export const organisationSettingsSection: SettingsSection = {
  id: 'organisation',
  label: 'Organisation',
  labelKey: 'settings.title',
  namespace: 'tenants',
  description: { label: 'Name and contact', labelKey: 'settings.description' },
  permission: tenantsPermissions.profileRead,
  component: lazyPage(
    () => import('./OrganisationSection/OrganisationSection.js'),
    'OrganisationSection',
  ),
};
