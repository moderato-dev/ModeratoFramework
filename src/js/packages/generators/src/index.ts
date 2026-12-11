import { existsSync } from 'node:fs';
import { resolve } from 'node:path';
import type { PlopTypes } from '@turbo/gen';
import { writeFeature } from './generate.js';
import { validateFeatureName } from './names.js';

export { featureTemplate, type FeatureOptions, type FeatureTemplate } from './feature.js';
export { renderFeature, writeFeature } from './generate.js';
export { featureNames, validateFeatureName, type FeatureNames } from './names.js';

interface Answers {
  name: string;
  directory: string;
  scope: string;
  moderatoVersion: string;
  /** Added by turbo gen. */
  turbo?: { paths: { root: string } };
}

/** Registers `moderato-feature`. An app's `turbo/generators/config.ts`: `export default registerModeratoGenerators;`. */
export function registerModeratoGenerators(plop: PlopTypes.NodePlopAPI): void {
  plop.setGenerator('moderato-feature', {
    description: 'A feature package: lazy routes, typed API client, URL state, locales (en/nl/fr/de), tests',
    prompts: [
      {
        type: 'input',
        name: 'name',
        message: 'Feature name (kebab-case, e.g. customer-notes)',
        validate: validateFeatureName,
      },
      { type: 'input', name: 'directory', message: 'Parent directory of feature packages', default: 'src/js/features' },
      { type: 'input', name: 'scope', message: 'npm scope of the app packages', default: '@app' },
      { type: 'input', name: 'moderatoVersion', message: 'Version of the @moderato packages', default: '0.1.0' },
    ],
    actions: [
      async (answers) => {
        const a = answers as Answers;
        const root = await writeFeature(
          resolve(a.turbo?.paths.root ?? plop.getDestBasePath(), a.directory),
          { name: a.name, scope: a.scope, moderatoVersion: a.moderatoVersion },
          existsSync,
        );
        return `Created ${root}. Next: pnpm install, add the feature to the app's routes, i18n namespaces and dependencies.`;
      },
    ],
  });
}
