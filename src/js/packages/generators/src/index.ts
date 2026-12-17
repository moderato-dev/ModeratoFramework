import { existsSync } from 'node:fs';
import { resolve } from 'node:path';
import type { PlopTypes } from '@turbo/gen';
import { writeFeature } from './generate.js';
import { featureNames, validateFeatureName } from './names.js';

export { featureTemplate, type FeatureOptions, type FeatureTemplate } from './feature.js';
export { renderFeature, writeFeature } from './generate.js';
export { featureNames, validateFeatureName, type FeatureNames } from './names.js';

interface Answers {
  name: string;
  directory: string;
  scope: string;
  moderatoVersion: string;
  languages?: string[];
  /** Added by turbo gen. */
  turbo?: { paths: { root: string } };
}

/** Answers an app fixes once (its `turbo/generators/config.ts`) instead of asking for them on every feature. */
export type GeneratorDefaults = Partial<Pick<Answers, 'directory' | 'scope' | 'moderatoVersion' | 'languages'>>;

const questions = (fixed: GeneratorDefaults): PlopTypes.PromptQuestion[] =>
  (
    [
      {
        type: 'input',
        name: 'name',
        message: 'Feature name (kebab-case, e.g. customer-notes)',
        validate: validateFeatureName,
      },
      { type: 'input', name: 'directory', message: 'Parent directory of feature packages', default: 'src/js/features' },
      { type: 'input', name: 'scope', message: 'npm scope of the app packages', default: '@app' },
      { type: 'input', name: 'moderatoVersion', message: 'Version of the @moderato-dev packages', default: '0.1.0' },
    ] satisfies PlopTypes.PromptQuestion[]
  ).filter((question) => !(question.name in fixed));

/**
 * Registers `moderato-feature`. An app's `turbo/generators/config.ts`:
 * `registerModeratoGenerators(plop, { directory: 'src/js/features', scope: '@acme', moderatoVersion: '1.2.0', languages: ['en', 'nl'] })`; the fixed answers are not asked.
 */
export function registerModeratoGenerators(plop: PlopTypes.NodePlopAPI, fixed: GeneratorDefaults = {}): void {
  plop.setGenerator('moderato-feature', {
    description:
      'A feature package: lazy routes, typed API client, URL state, locales (the app languages, default en/nl), tests',
    prompts: questions(fixed),
    actions: [
      async (answers) => {
        const a = { ...(answers as Answers), ...fixed };
        const root = await writeFeature(
          resolve(a.turbo?.paths.root ?? plop.getDestBasePath(), a.directory),
          {
            name: a.name,
            scope: a.scope,
            moderatoVersion: a.moderatoVersion,
            ...(a.languages ? { languages: a.languages } : {}),
          },
          existsSync,
        );
        const { camel } = featureNames(a.name);
        return `Created ${root}. Next: add "${a.scope}/features-${featureNames(a.name).kebab}": "workspace:*" to the app's package.json, register ${camel}Feature and ${camel}Messages in the app (features.ts), pnpm install.`;
      },
    ],
  });
}
