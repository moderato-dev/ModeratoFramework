// @vitest-environment node
import { spawnSync } from 'node:child_process';
import { cpSync, globSync, mkdirSync, realpathSync, symlinkSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import ts from 'typescript';
import { describe, expect, it } from 'vitest';
import { bindingApp, packageRoot } from './binding-app.js';

const contracts = 'node_modules/@moderato-dev/ui-contracts';

// This package as npm installs it: built files in a real folder, not a workspace link.
function installContracts(root: string) {
  const folder = join(root, contracts);
  mkdirSync(folder, { recursive: true });
  cpSync(join(packageRoot, 'package.json'), join(folder, 'package.json'));
  for (const file of globSync('**/*.{ts,tsx}', { cwd: join(packageRoot, 'src') })) {
    const source = join(packageRoot, 'src', file);
    const target = join(folder, 'dist', file);
    mkdirSync(dirname(target), { recursive: true });
    if (file.endsWith('.stories.tsx')) {
      cpSync(source, target);
      continue;
    }
    const { outputText } = ts.transpileModule(ts.sys.readFile(source) ?? '', {
      fileName: source,
      compilerOptions: {
        target: ts.ScriptTarget.ES2023,
        module: ts.ModuleKind.ESNext,
        jsx: ts.JsxEmit.ReactJSX,
      },
    });
    writeFileSync(target.replace(/\.tsx?$/, '.js'), outputText);
  }
  for (const name of ['vite', 'vitest']) {
    symlinkSync(
      realpathSync(join(packageRoot, 'node_modules', name)),
      join(root, 'node_modules', name),
    );
  }
}

// Renders every story of one file in a Vitest run of the app.
const storiesTest = (file: string) => `import { renderToString } from 'react-dom/server';
import { expect, it } from 'vitest';
const { default: meta, ...stories } = await import('../${contracts}/dist/${file}');
it.each(Object.entries(stories))('%s', (_, story) => {
  expect(renderToString(story.render())).toContain('@acme/ui-base:');
});`;

// Runs the tests of the app in a Vitest of its own.
function runTests(files: Record<string, string>) {
  const app = bindingApp(
    {
      'vitest.config.js': `import { moderatoUi } from '@moderato-dev/ui-contracts/vite';
export default {
  plugins: [moderatoUi({ combine: ['@acme/ui-base', '@acme/ui-map-leaflet'], typesFile: false })],
};`,
      ...files,
    },
    installContracts,
  );
  const env = Object.fromEntries(
    Object.entries(process.env).filter(([name]) => !name.startsWith('VITEST')),
  );
  const vitest = join(app.root, 'node_modules/vitest/vitest.mjs');
  return spawnSync(process.execPath, [vitest, 'run'], { cwd: app.root, env, encoding: 'utf8' });
}

describe('An installed ui-contracts under Vitest', () => {
  it('renders the bound components in its stories, the generated docs pages too', () => {
    const run = runTests({
      'src/stack.test.js': storiesTest('layout/Stack/Stack.stories.tsx'),
      'src/docs.test.js': storiesTest('Docs.gen.stories.tsx'),
    });
    expect(run.status, run.stdout + run.stderr).toBe(0);
  }, 60_000);

  // `package.json` of the app does not name the sets: like a feature, whose sets are development dependencies.
  it('gives the components of an installed set the environment of the provider', () => {
    const run = runTests({
      'node_modules/@acme/ui-base/index.js': `import { useUiEnvironment } from '@moderato-dev/ui-contracts';
export const Button = () => 'environment: ' + typeof useUiEnvironment().navigate;`,
      'src/environment.test.js': `import { createElement } from 'react';
import { renderToString } from 'react-dom/server';
import { expect, it } from 'vitest';
import { UiProvider } from '@moderato-dev/ui-contracts';
import { Button } from '@moderato-dev/ui-contracts/components';
it('has one context', () => {
  const page = createElement(UiProvider, { navigate: () => {} }, createElement(Button));
  expect(renderToString(page)).toContain('environment: function');
});`,
    });
    expect(run.status, run.stdout + run.stderr).toBe(0);
  }, 60_000);
});
