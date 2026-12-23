import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import js from '@eslint/js';
import type { ESLint, Linter } from 'eslint';
import prettier from 'eslint-config-prettier';
import jsxA11y from 'eslint-plugin-jsx-a11y';
import reactHooks from 'eslint-plugin-react-hooks';
import globals from 'globals';
import tseslint from 'typescript-eslint';
import { featureBoundaries } from './rules/feature-boundaries.js';
import { noUiPlumbing } from './rules/no-ui-plumbing.js';
import { shownMutationError } from './rules/shown-mutation-error.js';

export { featureBoundaries, noUiPlumbing, shownMutationError };

/**
 * - `library`: framework/shared package (React allowed).
 * - `feature`: `features-*` package: feature boundaries + business components without UI plumbing.
 * - `ui-adapter`: implements ui-contracts: no business code (queries, API, shell, features, network).
 * - `app`: thin app composing shell, adapter and features.
 * - `node`: CLIs, build plugins, configs.
 */
export type ModeratoRole = 'library' | 'feature' | 'ui-adapter' | 'app' | 'node';

export interface ModeratoConfigOptions {
  /** Directory of the package's `tsconfig.json` and `package.json` (usually `import.meta.dirname`). */
  tsconfigRootDir: string;
  role: ModeratoRole;
  /** Type-aware rules (strict-type-checked). Default `true`. */
  typeChecked?: boolean;
  /** Extra ignore globs. */
  ignores?: string[];
}

export const plugin: ESLint.Plugin = {
  meta: { name: '@moderato-dev/eslint-config', version: '0.1.0' },
  rules: {
    'feature-boundaries': featureBoundaries,
    'no-ui-plumbing': noUiPlumbing,
    'shown-mutation-error': shownMutationError,
  },
};

const tsFiles = ['**/*.{ts,tsx,mts,cts}'];
const jsxFiles = ['**/*.{tsx,jsx}'];
const testAndStoryFiles = [
  '**/*.{test,spec,stories}.{ts,tsx}',
  '**/test/**',
  '**/e2e/**',
  '**/.storybook/**',
];

/** Restricted for UI adapters: business logic and data access belong to features and the shell. */
const businessImports = [
  {
    group: ['@tanstack/react-query', '@tanstack/query-*'],
    message: 'UI components hold no server state; features fetch data.',
  },
  {
    group: ['@moderato-dev/api', '@moderato-dev/api/*'],
    message: 'UI components do not call the API.',
  },
  {
    group: ['@moderato-dev/shell', '@moderato-dev/shell/*'],
    message: 'UI components do not depend on the shell.',
  },
  {
    group: ['**/web-features/**', '@*/features-*'],
    message: 'UI components never import features.',
  },
];

function packageName(dir: string): string {
  const pkg = JSON.parse(readFileSync(join(dir, 'package.json'), 'utf8')) as { name?: string };
  if (!pkg.name) {
    throw new Error(`${join(dir, 'package.json')} has no name`);
  }
  return pkg.name;
}

/** The Moderato flat config for one package. */
export function moderato(options: ModeratoConfigOptions): Linter.Config[] {
  const { tsconfigRootDir, role, typeChecked = true } = options;
  const react = role !== 'node';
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
    configs.push(
      { files: jsxFiles, ...reactHooks.configs.flat['recommended-latest'] },
      { files: jsxFiles, ...jsxA11y.flatConfigs.strict },
    );
  }

  if (react) {
    configs.push({
      files: tsFiles,
      ignores: testAndStoryFiles,
      plugins: { moderato: plugin },
      rules: { 'moderato/shown-mutation-error': 'error' },
    });
  }

  if (role === 'feature') {
    configs.push(
      {
        files: tsFiles,
        plugins: { moderato: plugin },
        rules: {
          'moderato/feature-boundaries': [
            'error',
            { packageName: packageName(tsconfigRootDir), packageRoot: tsconfigRootDir },
          ],
        },
      },
      {
        files: testAndStoryFiles,
        rules: {
          'moderato/feature-boundaries': [
            'error',
            {
              packageName: packageName(tsconfigRootDir),
              packageRoot: tsconfigRootDir,
              allowAdapters: true,
            },
          ],
        },
      },
      {
        files: ['**/*.tsx'],
        ignores: testAndStoryFiles,
        plugins: { moderato: plugin },
        rules: { 'moderato/no-ui-plumbing': 'error' },
      },
    );
  }

  if (role === 'ui-adapter') {
    configs.push({
      files: tsFiles,
      ignores: testAndStoryFiles,
      rules: {
        'no-restricted-imports': ['error', { patterns: businessImports }],
        'no-restricted-globals': [
          'error',
          { name: 'fetch', message: 'UI components do not call the network.' },
          { name: 'XMLHttpRequest', message: 'UI components do not call the network.' },
        ],
      },
    });
  }

  configs.push({
    files: testAndStoryFiles,
    rules: { '@typescript-eslint/no-non-null-assertion': 'off' },
  });
  configs.push(prettier, {
    // After Prettier: eslint-config-prettier turns `curly` off; with 'all' it never conflicts.
    rules: {
      curly: ['error', 'all'],
      'max-lines': ['warn', { max: 150, skipBlankLines: true, skipComments: true }],
    },
  });
  return configs;
}

export default moderato;
