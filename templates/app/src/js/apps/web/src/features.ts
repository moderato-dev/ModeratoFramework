import type { NamespaceDefinition } from '@moderato-dev/i18n';
import { homeFeature } from './home.js';
// features:import

/**
 * Every feature of the app; the order is the navigation order. `pnpm gen:feature` creates a feature package: add the package to
 * package.json ("@moderatoapp/features-<name>": "workspace:*"), then its import, feature and messages below.
 */
export const features = [
  homeFeature,
  // features:list
] as const;

/** The i18n namespaces of the features. */
export const featureMessages: NamespaceDefinition[] = [
  // features:messages
];
