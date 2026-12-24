import { featureNames, kebabOf } from '../names.js';
import { detailPage } from './detail-page.js';
import { listPage } from './list-page.js';
import { locales } from './locales.js';
import type { FeatureOptions, FeatureTemplate } from './options.js';
import { detailPageTest, listPageTest, testBackend } from './page-tests.js';
import {
  json,
  packageJson,
  tsconfig,
  tsconfigBuild,
  eslintConfig,
  vitestConfig,
  testSetup,
} from './package-files.js';
import { queriesModule, i18nModule, routesModule, indexModule } from './sources.js';

export type { FeatureOptions, FeatureTemplate } from './options.js';

/** The files of a new feature package, without the generated sources. */
export function featureTemplate(options: FeatureOptions): FeatureTemplate {
  const n = featureNames(options.name);
  const permission = options.permission ?? `${kebabOf(options.module)}.${n.kebab}.list`;
  const languages = options.languages ?? ['en', 'nl'];
  const available = locales(n);
  const base = languages[0] ?? 'en';
  const apiModule = `${options.scope}/api/${kebabOf(options.module)}`;
  const starter = (language: string) =>
    available[language] ?? available[base] ?? available.en ?? {};
  const localeFiles = Object.fromEntries(
    languages.map((language) => [`src/locales/${language}.json`, json(starter(language))]),
  );
  return {
    directory: n.kebab,
    packageName: `${options.scope}/features-${n.kebab}`,
    namespace: n.kebab,
    apiModule,
    baseLocalePath: `src/locales/${base}.json`,
    files: {
      'package.json': packageJson(n, options),
      'tsconfig.json': tsconfig,
      'tsconfig.build.json': tsconfigBuild,
      'eslint.config.js': eslintConfig,
      'vitest.config.ts': vitestConfig,
      'test/setup.ts': testSetup,
      'test/app.tsx': testBackend(n, options.module, permission),
      ...localeFiles,
      'src/queries.ts': queriesModule(n, apiModule),
      'src/i18n.ts': i18nModule(n, languages),
      [`src/pages/${n.pascal}ListPage/${n.pascal}ListPage.tsx`]: listPage(n),
      [`src/pages/${n.pascal}ListPage/${n.pascal}ListPage.test.tsx`]: listPageTest(n),
      [`src/pages/${n.pascal}DetailPage/${n.pascal}DetailPage.tsx`]: detailPage(n),
      [`src/pages/${n.pascal}DetailPage/${n.pascal}DetailPage.test.tsx`]: detailPageTest(n),
      'src/routes.ts': routesModule(n),
      'src/index.ts': indexModule(n, permission),
    },
  };
}
