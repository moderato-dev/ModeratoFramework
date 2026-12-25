import { defineFeature } from '@moderato-dev/shell';
import { tenantsPermissions } from './lib/tenantsPermissions.js';
import { tenantRoute, tenantsRoute } from './routes.js';

export { TenantChooser } from './components/TenantChooser.js';
export { TenantSwitcher } from './components/TenantSwitcher.js';
export { tenantsMessages } from './i18n.js';
export { organisationSettingsSection } from './settings/index.js';
export { useIsPlatformAdmin } from './lib/useIsPlatformAdmin.js';

/** The screens of the platform administrator: `/tenants` and `/tenants/<id>`. Tenant data stays closed. */
export const tenantsFeature = defineFeature({
  id: 'tenants',
  routes: [tenantsRoute, tenantRoute],
  navigation: [
    {
      label: 'Organisations',
      labelKey: 'title',
      namespace: 'tenants',
      to: '/tenants',
      permission: tenantsPermissions.read,
    },
  ],
});
