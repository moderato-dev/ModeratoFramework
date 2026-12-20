import type { FeatureNames } from '../names.js';
import type { FeatureOptions } from './options.js';

export const json = (value: unknown) => `${JSON.stringify(value, null, 2)}\n`;

/** Pinned like the rest of the workspace (save-exact): bump with the framework. */
export const toolVersions = {
  '@tanstack/react-form': '1.33.6',
  '@tanstack/react-query': '5.108.7',
  '@tanstack/react-router': '1.171.0',
  '@testing-library/jest-dom': '8.0.0',
  '@testing-library/react': '16.3.3',
  '@testing-library/dom': '10.4.2',
  '@testing-library/user-event': '14.6.15',
  '@types/react': '19.3.3',
  '@types/react-dom': '19.3.0',
  eslint: '9.39.5',
  jsdom: '31.1.0',
  orval: '8.54.0',
  react: '19.3.1',
  'react-dom': '19.3.1',
  typescript: '6.0.3',
  vitest: '5.1.2',
} as const;

/** The host's OpenAPI document, written by the .NET host build (ADR-0048: filtered per module with `--tags` until #85). */
export const hostDocument = (o: Pick<FeatureOptions, 'app'>) => `../../${o.app}.Host/openapi/${o.app}.Host.json`;

export function packageJson(n: FeatureNames, o: FeatureOptions) {
  const m = o.moderatoVersion;
  return json({
    name: `${o.scope}/features-${n.kebab}`,
    version: '0.1.0',
    private: true,
    type: 'module',
    sideEffects: false,
    exports: { '.': { types: './dist/index.d.ts', default: './dist/index.js' } },
    files: ['dist'],
    scripts: {
      generate: `moderato-api generate --input ${hostDocument(o)} --tags ${o.module} --output src/api/generated && moderato-i18n generate`,
      build: `moderato-api check --input ${hostDocument(o)} --tags ${o.module} --output src/api/generated && moderato-i18n check && tsc -p tsconfig.build.json`,
      typecheck: 'tsc -p tsconfig.json',
      lint: 'eslint . && moderato-i18n validate --sources src',
      test: 'vitest run',
    },
    dependencies: {},
    peerDependencies: {
      '@moderato-dev/api': m,
      '@moderato-dev/i18n': m,
      '@moderato-dev/shell': m,
      '@moderato-dev/ui-contracts': m,
      '@tanstack/react-form': '^1.33.0',
      '@tanstack/react-query': '^5.108.0',
      '@tanstack/react-router': '^1.171.0',
      react: '^19.0.0',
    },
    devDependencies: {
      '@moderato-dev/api': m,
      '@moderato-dev/eslint-config': m,
      '@moderato-dev/i18n': m,
      '@moderato-dev/shell': m,
      '@moderato-dev/tsconfig': m,
      '@moderato-dev/ui-contracts': m,
      '@moderato-dev/ui-tailwind': m,
      ...toolVersions,
    },
  });
}

export const tsconfig = json({
  extends: '@moderato-dev/tsconfig/library.json',
  compilerOptions: { noEmit: true, rootDir: '.', types: ['@testing-library/jest-dom/vitest'] },
  include: ['src', 'test', '*.ts'],
});

export const tsconfigBuild = json({
  extends: '@moderato-dev/tsconfig/library.json',
  compilerOptions: { rootDir: 'src', outDir: 'dist' },
  include: ['src'],
  exclude: ['src/**/*.test.tsx'],
});

export const eslintConfig = `import { moderato } from '@moderato-dev/eslint-config';

export default moderato({ tsconfigRootDir: import.meta.dirname, role: 'feature' });
`;

export const vitestConfig = `import { defineConfig } from 'vitest/config';

export default defineConfig({
  // The first test of each page file loads its lazy route cold: allow more than the default 5 s.
  test: { environment: 'jsdom', setupFiles: ['./test/setup.ts'], css: false, testTimeout: 15_000 },
});
`;

export const testSetup = `import '@testing-library/jest-dom/vitest';
import { cleanup, configure } from '@testing-library/react';
import { afterEach } from 'vitest';

configure({ asyncUtilTimeout: 4000 });   // the first lazy route of a run can take longer than the default second on a loaded machine
afterEach(cleanup);

// jsdom has no <dialog> methods: the Dialog contract calls them.
HTMLDialogElement.prototype.showModal = function showModal(this: HTMLDialogElement) {
  this.setAttribute('open', '');
};
HTMLDialogElement.prototype.close = function close(this: HTMLDialogElement) {
  this.removeAttribute('open');
};
`;
