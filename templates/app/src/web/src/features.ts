import type { NamespaceDefinition } from '@moderato-dev/i18n';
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
  // features:list
] as const;

export const featureMessages: NamespaceDefinition[] = [
  //#if (tenantDb && bff)
  tenantsMessages,
  //#endif
  // features:messages
];
