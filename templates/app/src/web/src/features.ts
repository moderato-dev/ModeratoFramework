import type { NamespaceDefinition } from '@moderato-dev/i18n';
import { homeFeature } from './home.js';
// features:import

// Order = navigation order. `pnpm gen:feature` adds a feature's import, entry and messages here.
export const features = [
  homeFeature,
  // features:list
] as const;

export const featureMessages: NamespaceDefinition[] = [
  // features:messages
];
