import { featureNames } from '../names.js';
import { listPage, pageTest } from './list-page.js';
import { locales } from './locales.js';
import { openApi } from './openapi.js';
import type { FeatureOptions, FeatureTemplate } from './options.js';
import { json, packageJson, tsconfig, tsconfigBuild, eslintConfig, vitestConfig, testSetup } from './package-files.js';
import { apiModule, searchModule, i18nModule, routesModule, indexModule } from './sources.js';

export type { FeatureOptions, FeatureTemplate } from './options.js';
export { hostDocument } from './package-files.js';

/** The files of a new feature package, without the generated sources. */
export function featureTemplate(options: FeatureOptions): FeatureTemplate {
  const n = featureNames(options.name);
  const permission = options.permission ?? `${n.kebab}.read`;
  const languages = options.languages ?? ['en', 'nl'];
  const available = locales(n);
  const base = languages[0] ?? 'en';
  const starter = (language: string) => available[language] ?? available[base] ?? available.en ?? {};
  const localeFiles = Object.fromEntries(
    languages.map((language) => [`src/locales/${language}.json`, json(starter(language))]),
  );
  return {
    directory: n.kebab,
    packageName: `${options.scope}/features-${n.kebab}`,
    namespace: n.kebab,
    starterOpenApi: openApi(n, options.module),
    tag: options.module,
    baseLocalePath: `src/locales/${base}.json`,
    files: {
      'package.json': packageJson(n, options),
      'tsconfig.json': tsconfig,
      'tsconfig.build.json': tsconfigBuild,
      'eslint.config.js': eslintConfig,
      'vitest.config.ts': vitestConfig,
      'test/setup.ts': testSetup,
      ...localeFiles,
      'src/api/index.ts': apiModule(n),
      'src/search.ts': searchModule(n),
      'src/i18n.ts': i18nModule(n, languages),
      [`src/pages/${n.pascal}ListPage/${n.pascal}ListPage.tsx`]: listPage(n),
      [`src/pages/${n.pascal}ListPage/${n.pascal}ListPage.test.tsx`]: pageTest(n, options.module),
      'src/routes.ts': routesModule(n),
      'src/index.ts': indexModule(n, permission),
    },
  };
}
