import type { NamespaceDefinition } from '@moderato-dev/i18n';
//#if (bff)
import { auditFeature, auditMessages, auditTexts } from '@moderato-dev/module-audit';
//#endif
//#if (userScreens)
import { identityFeature, identityMessages } from '@moderato-dev/module-identity';
//#endif
//#if (tenantDb && bff)
import { tenantsFeature, tenantsMessages } from '@moderato-dev/module-tenants';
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
