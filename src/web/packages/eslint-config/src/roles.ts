import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import type { Linter } from 'eslint';
import jsxA11y from 'eslint-plugin-jsx-a11y';
import reactHooks from 'eslint-plugin-react-hooks';
import { jsxFiles, testAndStoryFiles, tsFiles } from './files.js';
import { plugin } from './plugin.js';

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

/** Every role that renders React. */
export const reactConfigs: Linter.Config[] = [
  { files: jsxFiles, ...reactHooks.configs.flat['recommended-latest'] },
  { files: jsxFiles, ...jsxA11y.flatConfigs.strict },
  {
    files: tsFiles,
    ignores: testAndStoryFiles,
    plugins: { moderato: plugin },
    rules: { 'moderato/one-component': 'error', 'moderato/shown-mutation-error': 'error' },
  },
];

/** Role `feature`: boundaries, and business components without UI plumbing. */
export const featureConfigs = (packageRoot: string): Linter.Config[] => [
  {
    files: tsFiles,
    plugins: { moderato: plugin },
    rules: {
      'moderato/feature-boundaries': [
        'error',
        { packageName: packageName(packageRoot), packageRoot },
      ],
    },
  },
  {
    files: testAndStoryFiles,
    rules: {
      'moderato/feature-boundaries': [
        'error',
        {
          packageName: packageName(packageRoot),
          packageRoot,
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
];

/** Pages of features and apps: `lazyRouteComponent` reloads the tab by itself when a deploy removed the file. */
export const lazyPageConfig: Linter.Config = {
  files: tsFiles,
  rules: {
    'no-restricted-imports': [
      'error',
      {
        paths: [
          {
            name: '@tanstack/react-router',
            importNames: ['lazyRouteComponent'],
            message: 'Use lazyPage from @moderato-dev/shell: it never reloads the tab by itself.',
          },
        ],
      },
    ],
  },
};

/** Tests of features and apps: `library` and `ui-adapter` tests check labels and names themselves. */
export const testIdConfig = (files: string[]): Linter.Config => ({
  files,
  plugins: { moderato: plugin },
  rules: { 'moderato/test-id-query': 'error' },
});

/** Role `e2e`: every file is test code, page objects and actions too. */
export const e2eConfigs: Linter.Config[] = [
  testIdConfig(tsFiles),
  { files: tsFiles, rules: { '@typescript-eslint/no-non-null-assertion': 'off' } },
];

const accountImports = [
  {
    group: [
      '@moderato-dev/shell',
      '@moderato-dev/shell/*',
      '@moderato-dev/api',
      '@moderato-dev/api/*',
    ],
    message: 'The sign-in pages run before there is a session: no shell or API client (ADR-0069).',
  },
  {
    group: ['**/web-features/**', '@*/features-*', '@moderato-dev/module-*', '@tanstack/*'],
    message: 'The sign-in pages hold no feature code (ADR-0069).',
  },
];

/** The sign-in bundle (ADR-0069): role `account`, and `account/` of an app, which also takes nothing from the app's `src`. */
export const accountConfig = (role: 'account' | 'app'): Linter.Config => ({
  files: role === 'account' ? tsFiles : ['account/**/*.{ts,tsx}'],
  ignores: testAndStoryFiles,
  rules: {
    'no-restricted-imports': [
      'error',
      {
        patterns:
          role === 'account'
            ? accountImports
            : [
                ...accountImports,
                {
                  group: ['**/src/**'],
                  message: 'The sign-in pages use nothing of the app itself (ADR-0069).',
                },
              ],
      },
    ],
  },
});

/** Role `ui-adapter`: no business code. */
export const uiAdapterConfig: Linter.Config = {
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
};
