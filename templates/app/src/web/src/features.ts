import type { NamespaceDefinition } from '@moderato-dev/i18n';
//#if (bff)
import { auditFeature, auditMessages, auditTexts } from '@moderato-dev/module-audit';
//#endif
//#if (userScreens)
import {
  identityFeature,
  identityMessages,
  rolesAdminPart,
  usersAdminPart,
} from '@moderato-dev/module-identity';
//#endif
//#if (tenantDb && bff)
import {
  organisationSettingsSection,
  tenantsFeature,
  tenantsMessages,
} from '@moderato-dev/module-tenants';
//#endif
//#if (userScreens || (tenantDb && bff))
import {
  //#if (userScreens)
  adminArea,
  //#endif
  //#if (tenantDb && bff)
  tenantSettings,
  //#endif
} from '@moderato-dev/shell';
//#endif
import { homeFeature } from './home.js';
// features:import

// Order = navigation order. `pnpm gen:feature` adds a feature's import, entry and messages here.
export const features = [
  homeFeature,
  //#if (tenantDb && bff)
  tenantsFeature,
  //#endif
  //#if (userScreens)
  identityFeature,
  //#endif
  //#if (tenantDb && bff)
  tenantSettings([organisationSettingsSection]),
  //#endif
  //#if (userScreens)
  // One place for the admin: the screens above, by what the admin may open.
  adminArea([
    usersAdminPart,
    rolesAdminPart,
    //#if (tenantDb && bff)
    {
      id: 'settings',
      label: 'Settings',
      description: { label: 'Name and contact of the organisation.' },
      to: '/settings',
      permission: 'tenants.profile.read',
    },
    //#endif
  ]),
  //#endif
  //#if (bff)
  auditFeature,
  //#endif
  // features:list
] as const;

export const featureMessages: NamespaceDefinition[] = [
  //#if (tenantDb && bff)
  tenantsMessages,
  //#endif
  //#if (userScreens)
  identityMessages,
  //#endif
  //#if (bff)
  auditMessages,
  auditTexts(import.meta.glob('../../*/*.Domain.Shared/locales/*.json', { import: 'default' })),
  //#endif
  // features:messages
];
