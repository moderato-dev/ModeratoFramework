import { existsSync, readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import type { PlopTypes } from '@turbo/gen';
import { wireFeatureIntoAreasFile } from './areas.js';
import { writeFeatureE2e } from './e2e.js';
import { writeFeature } from './generate.js';
import { featureNames, validateFeatureName } from './names.js';

export { featureTemplate, type FeatureOptions, type FeatureTemplate } from './feature/index.js';
export { areasPath, wireFeatureIntoAreas, wireFeatureIntoAreasFile } from './areas.js';
export { renderFeature, writeFeature } from './generate.js';
export { e2eTestsPath, featureE2e, writeFeatureE2e } from './e2e.js';
export { featureNames, validateFeatureName, type FeatureNames } from './names.js';

interface Answers {
  name: string;
  module: string;
  directory: string;
  scope: string;
  app: string;
  moderatoVersion: string;
  languages?: string[];
  /** Added by turbo gen. */
  turbo?: { paths: { root: string } };
}

/** Answers an app fixes once (its `turbo/generators/config.ts`) instead of asking for them on every feature. */
export type GeneratorDefaults = Partial<
  Pick<Answers, 'directory' | 'scope' | 'app' | 'module' | 'moderatoVersion' | 'languages'>
>;

const questions = (fixed: GeneratorDefaults): PlopTypes.PromptQuestion[] =>
  (
    [
      {
        type: 'input',
        name: 'name',
        message: 'Feature name (kebab-case, e.g. customer-notes)',
        validate: validateFeatureName,
      },
      {
        type: 'input',
        name: 'module',
        message: 'Backend module of the feature, PascalCase (the OpenAPI tag, e.g. Catalog)',
        validate: (value: string) =>
          /^[A-Z][A-Za-z0-9]*$/.test(value) || 'PascalCase, like the module name (Catalog)',
      },
      {
        type: 'input',
        name: 'directory',
        message: 'Parent directory of feature packages',
        default: 'src/web-features',
      },
      {
        type: 'input',
        name: 'app',
        message: 'App name in PascalCase (the host is <App>.Host)',
        default: 'App',
      },
      { type: 'input', name: 'scope', message: 'npm scope of the app packages', default: '@app' },
      {
        type: 'input',
        name: 'moderatoVersion',
        message: 'Version of the @moderato-dev packages',
        validate: (value: string) =>
          value.trim() !== '' || 'The version of the @moderato-dev packages the app uses.',
      },
    ] satisfies PlopTypes.PromptQuestion[]
  ).filter((question) => !(question.name in fixed));

/**
 * Registers `moderato-feature`. An app's `turbo/generators/config.ts`:
 * `registerModeratoGenerators(plop, { directory: 'src/web-features', scope: '@acme', app: 'Acme' })`; the fixed answers are not asked.
 * Version of the `@moderato-dev` packages: the app's own `@moderato-dev/generators` in its root `package.json`, unless fixed here; neither: asked.
 * Languages: the app's `languages.json` (base + extra) in the root, unless fixed here; neither: en and nl.
 */
export function registerModeratoGenerators(
  plop: PlopTypes.NodePlopAPI,
  defaults: GeneratorDefaults = {},
): void {
  const moderatoVersion = defaults.moderatoVersion ?? pinnedVersion(plop.getDestBasePath());
  const fixed = { ...defaults, ...(moderatoVersion === undefined ? {} : { moderatoVersion }) };
  plop.setGenerator('moderato-feature', {
    description:
      "A feature package: lazy routes, queries from the app's API client, URL state, locales (the languages of languages.json), tests",
    prompts: questions(fixed),
    actions: [
      async (answers) => {
        const a = { ...(answers as Answers), ...fixed };
        const appRoot = a.turbo?.paths.root ?? plop.getDestBasePath();
        a.languages ??= appLanguages(appRoot);
        const root = await writeFeature(
          resolve(appRoot, a.directory),
          {
            name: a.name,
            scope: a.scope,
            app: a.app,
            module: a.module,
            moderatoVersion: a.moderatoVersion,
            ...(a.languages ? { languages: a.languages } : {}),
          },
          existsSync,
        );
        const { camel, kebab } = featureNames(a.name);
        const wroteE2e = writeFeatureE2e(appRoot, { name: a.name });
        const wiredAreas = wireFeatureIntoAreasFile(appRoot, { kebab, directory: a.directory });
        const e2e = wroteE2e
          ? ` End-to-end flows in src/e2e/tests/${kebab}/ (spec, actions, pages/).`
          : '';
        const area = wiredAreas
          ? ` Area @${kebab} added to the end-to-end areas.json (add the module's folder).`
          : '';
        return `Created ${root}.${e2e}${area} Next: add "${a.scope}/features-${kebab}": "workspace:*" to the app's package.json, register ${camel}Feature and ${camel}Messages in the app (features.ts), pnpm install; it calls ${a.scope}/api/<module>: after dotnet build, pnpm api:generate.`;
      },
    ],
  });
}

/** The languages of the app's `languages.json` (`{ "base": "en", "extra": ["nl"] }`), base first; none without the file. */
function appLanguages(appRoot: string): string[] | undefined {
  const file = join(appRoot, 'languages.json');
  if (!existsSync(file)) {
    return undefined;
  }
  const { base, extra = [] } = JSON.parse(readFileSync(file, 'utf8')) as {
    base: string;
    extra?: string[];
  };
  return [base, ...extra];
}

/** The version the app pins `@moderato-dev/generators` at: every `@moderato-dev` package has the same one (ADR-0038). */
function pinnedVersion(appRoot: string): string | undefined {
  const file = join(appRoot, 'package.json');
  if (!existsSync(file)) {
    return undefined;
  }
  const { dependencies, devDependencies } = JSON.parse(readFileSync(file, 'utf8')) as Record<
    'dependencies' | 'devDependencies',
    Record<string, string> | undefined
  >;
  const name = '@moderato-dev/generators';
  return devDependencies?.[name] ?? dependencies?.[name];
}
