import js from '@eslint/js';
import type { Linter } from 'eslint';
import prettier from 'eslint-config-prettier';
import globals from 'globals';
import tseslint from 'typescript-eslint';
import { testAndStoryFiles, tsFiles } from './files.js';
import {
  accountConfig,
  e2eConfigs,
  featureConfigs,
  lazyPageConfig,
  reactConfigs,
  testIdConfig,
  uiAdapterConfig,
} from './roles.js';

export { plugin } from './plugin.js';
export { featureBoundaries } from './rules/feature-boundaries.js';
export { noUiPlumbing } from './rules/no-ui-plumbing.js';
export { oneComponent } from './rules/one-component.js';
export { shownMutationError } from './rules/shown-mutation-error.js';
export { testIdQuery } from './rules/test-id-query.js';

/**
 * `library`: shared package; `feature`: `features-*` package, no UI plumbing; `ui-adapter`: implements ui-contracts;
 * `app`: composes shell, adapter and features; `account`: the sign-in pages; `node`: CLIs, build plugins, configs;
 * `e2e`: Playwright flows.
 */
export type ModeratoRole =
  'library' | 'feature' | 'ui-adapter' | 'app' | 'account' | 'node' | 'e2e';

export interface ModeratoConfigOptions {
  /** Directory of the package's `tsconfig.json` and `package.json` (usually `import.meta.dirname`). */
  tsconfigRootDir: string;
  role: ModeratoRole;
  /** Type-aware rules (strict-type-checked). Default `true`. */
  typeChecked?: boolean;
  /** Extra ignore globs. */
  ignores?: string[];
}

/** Numbers allowed without a name; every other number is a named constant (`const MAX_ROWS = 50`). */
const magicNumbers = {
  ignore: [-1, 0, 1, 2],
  ignoreArrayIndexes: true,
  ignoreEnums: true,
  ignoreNumericLiteralTypes: true,
  ignoreReadonlyClassProperties: true,
  ignoreTypeIndexes: true,
};

/** The Moderato flat config for one package. */
export function moderato(options: ModeratoConfigOptions): Linter.Config[] {
  const { tsconfigRootDir, role, typeChecked = true } = options;
  const react = role !== 'node' && role !== 'e2e';
  const configs: Linter.Config[] = [
    {
      ignores: [
        '**/dist/**',
        '**/coverage/**',
        '**/storybook-static/**',
        '**/*.gen.ts',
        '**/generated/**',
        ...(options.ignores ?? []),
      ],
    },
    js.configs.recommended,
    ...((typeChecked
      ? tseslint.configs.strictTypeChecked
      : tseslint.configs.strict) as Linter.Config[]),
    {
      languageOptions: {
        globals: react ? { ...globals.browser } : { ...globals.node },
        parserOptions: typeChecked
          ? { projectService: { allowDefaultProject: ['*.js', '*.mjs'] }, tsconfigRootDir }
          : { ecmaFeatures: { jsx: true } },
      },
    },
    {
      files: ['*.{js,mjs}', '*.config.{ts,mts}', '**/.storybook/**'],
      languageOptions: { globals: { ...globals.node } },
    },
    ...(typeChecked
      ? [{ files: ['**/*.{js,mjs,cjs}'], ...tseslint.configs.disableTypeChecked } as Linter.Config]
      : []),
    {
      files: tsFiles,
      rules: {
        '@typescript-eslint/consistent-type-imports': 'error',
        '@typescript-eslint/no-magic-numbers': ['error', magicNumbers],
        ...(typeChecked
          ? {
              '@typescript-eslint/restrict-template-expressions': [
                'error',
                { allowNumber: true },
              ] as Linter.RuleEntry,
            }
          : {}),
      },
    },
  ];

  if (react) {
    configs.push(...reactConfigs);
  }
  if (role === 'feature') {
    configs.push(...featureConfigs(tsconfigRootDir));
  }
  if (role === 'feature' || role === 'app') {
    configs.push(testIdConfig(testAndStoryFiles), lazyPageConfig);
  }
  if (role === 'account' || role === 'app') {
    configs.push(accountConfig(role));
  }
  if (role === 'account') {
    configs.push(testIdConfig(testAndStoryFiles));
  }
  if (role === 'e2e') {
    configs.push(...e2eConfigs);
  }
  if (role === 'ui-adapter') {
    configs.push(uiAdapterConfig);
  }

  configs.push({
    files: testAndStoryFiles,
    rules: {
      '@typescript-eslint/no-non-null-assertion': 'off',
      '@typescript-eslint/no-magic-numbers': 'off',
    },
  });
  configs.push(
    prettier,
    // After Prettier: eslint-config-prettier turns `curly` off; with 'all' it never conflicts.
    { rules: { curly: ['error', 'all'] } },
    {
      ignores: testAndStoryFiles,
      rules: { 'max-lines': ['error', { max: 150, skipBlankLines: true, skipComments: true }] },
    },
  );
  return configs;
}

export default moderato;
