// @vitest-environment node
import { spawnSync } from 'node:child_process';
import { cpSync, globSync, mkdirSync, realpathSync, symlinkSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import ts from 'typescript';
import { describe, expect, it } from 'vitest';
import { contractNames } from '../src/index.js';
import { baseSet, bindingApp, packageRoot } from './binding-app.js';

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

const vitestConfig = (
  sets: string[],
) => `import { moderatoUi } from '@moderato-dev/ui-contracts/vite';
export default { plugins: [moderatoUi({ combine: ${JSON.stringify(sets)}, typesFile: false })] };`;

function runVitest(root: string) {
  const env = Object.fromEntries(
    Object.entries(process.env).filter(([name]) => !name.startsWith('VITEST')),
  );
  const vitest = join(root, 'node_modules/vitest/vitest.mjs');
  const run = spawnSync(process.execPath, [vitest, 'run'], { cwd: root, env, encoding: 'utf8' });
  return { status: run.status, output: run.stdout + run.stderr };
}

describe('The contract stories of an installed ui-contracts', () => {
  it('render the bound components under Vitest, the generated docs pages too', () => {
    const app = bindingApp(
      {
        'vitest.config.js': vitestConfig(['@acme/ui-base', '@acme/ui-map-leaflet']),
        'src/stack.test.js': storiesTest('layout/Stack/Stack.stories.tsx'),
        'src/docs.test.js': storiesTest('Docs.gen.stories.tsx'),
      },
      installContracts,
    );
    const { status, output } = runVitest(app.root);
    expect(status, output).toBe(0);
  }, 60_000);
});

// As a generated feature: its adapter is a development dependency, so no package of the app names it.
describe('An installed component set', () => {
  it('reads the UI environment of the provider under Vitest', () => {
    const set = '@acme/ui-text';
    const app = bindingApp(
      {
        ...baseSet(
          '@acme/ui-base',
          contractNames.filter((name) => name !== 'Text'),
        ),
        ...baseSet(set, ['Text']),
        [`node_modules/${set}/index.js`]: `import { useUiEnvironment } from '@moderato-dev/ui-contracts';
export const Text = () => 'navigate: ' + typeof useUiEnvironment().navigate;`,
        'vitest.config.js': vitestConfig(['@acme/ui-base', '@acme/ui-map-leaflet', set]),
        'src/text.test.js': `import { UiProvider } from '@moderato-dev/ui-contracts';
import { Text } from '@moderato-dev/ui-contracts/components';
import { createElement } from 'react';
import { renderToString } from 'react-dom/server';
import { expect, it } from 'vitest';
it('renders', () => {
  expect(renderToString(createElement(UiProvider, { navigate() {} }, createElement(Text)))).toContain('navigate: function');
});`,
      },
      installContracts,
    );
    const { status, output } = runVitest(app.root);
    expect(status, output).toBe(0);
  }, 60_000);

  it('gives the components of an installed set the environment of the provider', () => {
    const app = bindingApp(
      {
        'vitest.config.js': vitestConfig(['@acme/ui-base', '@acme/ui-map-leaflet']),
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
      },
      installContracts,
    );
    const { status, output } = runVitest(app.root);
    expect(status, output).toBe(0);
  }, 60_000);
});
