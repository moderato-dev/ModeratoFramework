// @vitest-environment node
import { readFileSync } from 'node:fs';
import { createElement, type ComponentType } from 'react';
import { renderToString } from 'react-dom/server';
import { build, createServer, type Rolldown } from 'vite';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { ModeratoUiOptions } from '../src/vite/index.js';
import { baseSet, bindingApp, type BindingApp } from './binding-app.js';

const base = '@acme/ui-base';
const leaflet = '@acme/ui-map-leaflet';
const missingMap = /'@acme\/features-venues' needs 'Map' of '@acme\/ui-map-contracts'/;

// The types file is written by the first build, as in an app: the second one is the release build.
async function release(app: BindingApp, options: ModeratoUiOptions) {
  await build(app.config(options)).catch(() => undefined);
  const { output } = (await build(app.config(options))) as Rolldown.RolldownOutput;
  const chunks = output.filter((o) => o.type === 'chunk');
  const loadedWith = (chunk: Rolldown.OutputChunk): Rolldown.OutputChunk[] => [
    chunk,
    ...chunks.filter((c) => chunk.imports.includes(c.fileName)).flatMap(loadedWith),
  ];
  const loaded = loadedWith(chunks.find((c) => c.isEntry)!);
  return { firstLoad: loaded.map((c) => c.code).join('\n'), chunks: chunks.map((c) => c.code) };
}

async function developmentPage(app: BindingApp, options: ModeratoUiOptions) {
  const server = await createServer({
    ...app.config(options),
    server: { middlewareMode: true, ws: false },
    optimizeDeps: { noDiscovery: true },
  });
  try {
    const { page } = (await server.ssrLoadModule('/src/main.ts')) as { page: ComponentType };
    return renderToString(createElement(page));
  } finally {
    await server.close();
  }
}

// Real builds and type checks: more than the default 5 s on a busy machine.
vi.setConfig({ testTimeout: 60_000 });

beforeEach(() => {
  vi.stubEnv('VITEST', undefined);
});

describe('A module that needs a contract of a second contract package', () => {
  it('builds when the app combines an implementation, with only the components it uses', async () => {
    const { firstLoad } = await release(bindingApp(), { combine: [base, leaflet] });
    expect(firstLoad).toContain('leaflet map at');
    expect(firstLoad).toContain('@acme/ui-base:Button');
    expect(firstLoad).not.toContain('@acme/ui-base:DateField');
  });

  it('stops the release build when no combined set has it, naming the module and the contract', async () => {
    await expect(release(bindingApp(), { combine: [base] })).rejects.toThrow(missingMap);
  });

  it('shows the error in its place in development; the rest of the page works', async () => {
    const html = await developmentPage(bindingApp(), { combine: [base] });
    expect(html).toContain('@acme/ui-base:Button');
    expect(html).toContain('role="alert"');
    expect(html.replaceAll('&#x27;', "'")).toMatch(missingMap);
  });

  it('runs in development with the implementation', async () => {
    const html = await developmentPage(bindingApp(), { combine: [base, leaflet] });
    expect(html).toContain('leaflet map at 51');
    expect(html).not.toContain('role="alert"');
  });
});

describe('Two installed copies of a contract package', () => {
  it('become one, so the app and its features share the React contexts', async () => {
    const copy = 'node_modules/@acme/features-venues/node_modules/@moderato-dev/ui-contracts';
    const app = bindingApp({
      [`${copy}/package.json`]: JSON.stringify({
        name: '@moderato-dev/ui-contracts',
        main: 'index.js',
      }),
      [`${copy}/index.js`]: "export const useToast = () => 'second copy';",
      'node_modules/@acme/features-venues/index.js': `import { useToast } from '@moderato-dev/ui-contracts';
export const Venue = () => useToast();`,
    });
    const { firstLoad } = await release(app, { combine: [base, leaflet] });
    expect(firstLoad).not.toContain('second copy');
    expect(firstLoad).toContain('useToast needs');
  });
});

describe('The type check of the binding', () => {
  const ownMap = (props: string) => ({
    'src/ui/index.ts': "export { Map } from './Map.js';",
    'src/ui/Map.tsx': `export const Map = ({ latitude }: ${props}) => <p>own map {latitude}</p>;`,
  });
  const own = { combine: [base, './src/ui/index.ts'] };

  it('passes for an own component with the props of the contract', async () => {
    const app = bindingApp(ownMap('{ latitude: number }'));
    expect((await release(app, own)).firstLoad).toContain('own map');
    expect(app.typeErrors()).toEqual([]);
  });

  it('fails for an own component with other props', async () => {
    const app = bindingApp(ownMap('{ latitude: string }'));
    await developmentPage(app, own);
    expect(app.typeErrors().join('\n')).toMatch(/Types of property 'Map' are incompatible/);
  });

  it('fails for a replacement with other props', async () => {
    const app = bindingApp({
      'src/Button.tsx': 'export const Button = (p: { onPress: number }) => <b>{p.onPress}</b>;',
    });
    await developmentPage(app, {
      combine: [base, leaflet],
      replace: { Button: './src/Button.tsx' },
    });
    expect(app.typeErrors().join('\n')).toMatch(/Types of property 'Button' are incompatible/);
  });

  it('fails for a missing implementation, naming the module and the contract', async () => {
    const app = bindingApp();
    await developmentPage(app, { combine: [base] });
    expect(app.typeErrors()).toEqual([expect.stringMatching(missingMap)]);
  });

  it('is never skipped: a release build with an outdated types file stops once and rewrites it', async () => {
    const app = bindingApp();
    const options = { combine: [base, leaflet] };
    await expect(build(app.config(options))).rejects.toThrow(/src\/ui\.gen\.ts was out of date/);
    expect(app.read('src/ui.gen.ts')).toContain(leaflet);
    await expect(build(app.config(options))).resolves.toBeDefined();
  });
});

describe('The build script of an app', () => {
  // The steps of the playground's `build`, run on the test app; other steps do not touch the binding.
  const { scripts } = JSON.parse(
    readFileSync(new URL('../../../playground/package.json', import.meta.url), 'utf8'),
  ) as { scripts: { build: string } };

  async function runBuildScript(app: BindingApp, options: ModeratoUiOptions) {
    for (const step of scripts.build.split(' && ')) {
      if (step === 'vite build') {
        await build(app.config(options));
      }
      if (step.startsWith('tsc ') && app.typeErrors().length > 0) {
        throw new Error(app.typeErrors().join('\n'));
      }
    }
  }

  // Stops once more on the rewritten types file, then passes.
  async function expectRecovery(app: BindingApp, options: ModeratoUiOptions) {
    await expect(runBuildScript(app, options)).rejects.toThrow(/src\/ui\.gen\.ts was out of date/);
    await expect(runBuildScript(app, options)).resolves.toBeUndefined();
  }

  it('recovers when the missing implementation is combined', async () => {
    const app = bindingApp();
    await expect(runBuildScript(app, { combine: [base] })).rejects.toThrow(missingMap);
    expect(app.typeErrors()).toEqual([expect.stringMatching(missingMap)]);
    await expectRecovery(app, { combine: [base, leaflet] });
  });

  it('recovers when a replacement is removed', async () => {
    const app = bindingApp({
      'src/ui.gen.ts':
        "import type * as Replacement1 from './Gone.js';\nexport type { Replacement1 };",
    });
    expect(app.typeErrors()).toEqual([expect.stringContaining('./Gone.js')]);
    await expectRecovery(app, { combine: [base, leaflet] });
  });

  it('still fails for an own component with other props', async () => {
    const app = bindingApp({
      'src/Button.tsx': 'export const Button = (p: { onPress: number }) => <b>{p.onPress}</b>;',
    });
    const options = { combine: [base, leaflet], replace: { Button: './src/Button.tsx' } };
    await expect(runBuildScript(app, options)).rejects.toThrow(/was out of date/);
    await expect(runBuildScript(app, options)).rejects.toThrow(/'Button' are incompatible/);
  });
});

describe('Combined sets', () => {
  const other = '@acme/ui-other';
  const withOther = () => bindingApp(baseSet(other, ['Button']));

  it('may not have the same component name twice', async () => {
    await expect(release(withOther(), { combine: [base, leaflet, other] })).rejects.toThrow(
      /'Button' is in two combined sets: '@acme\/ui-base' and '@acme\/ui-other'/,
    );
    await expect(developmentPage(withOther(), { combine: [base, leaflet, other] })).rejects.toThrow(
      /'Button' is in two combined sets/,
    );
  });

  it('give way to a component under replace, and only that one', async () => {
    const app = bindingApp({
      'src/Button.tsx': "export const Button = () => 'own button';",
      'src/main.ts': `import { Badge, Button } from '@moderato-dev/ui-contracts/components';
export const page = [Badge, Button];`,
    });
    const { firstLoad } = await release(app, {
      combine: [base, leaflet],
      replace: { Button: './src/Button.tsx' },
    });
    expect(firstLoad).toContain('own button');
    expect(firstLoad).toContain('@acme/ui-base:Badge');
    expect(firstLoad).not.toContain('@acme/ui-base:Button');
  });

  it.each<[string, ModeratoUiOptions, RegExp]>([
    ['a set that is not installed', { combine: ['@acme/ui-gone'] }, /'@acme\/ui-gone' is not/],
    ['a file that does not exist', { combine: ['./src/gone.ts'] }, /'\.\/src\/gone\.ts' is not/],
    [
      'a replacement of an unknown contract',
      { combine: [base, leaflet], replace: { Buton: leaflet } },
      /'Buton' is no contract/,
    ],
    [
      'a replacement without that export',
      { combine: [base, leaflet], replace: { Button: leaflet } },
      /'@acme\/ui-map-leaflet' has no export 'Button'/,
    ],
    [
      'an unknown lazy component',
      { combine: [base, leaflet], lazy: ['Buton'] },
      /'Buton' is no contract/,
    ],
  ])('refuse %s', async (_, options, message) => {
    await expect(build(bindingApp().config(options))).rejects.toThrow(message);
  });
});

describe('A component that only one page uses', () => {
  it('sits in a chunk beside the page: not in the first load, not in the page chunk', async () => {
    const { firstLoad, chunks } = await release(
      bindingApp({
        'src/main.ts': "export const page = () => import('./VenuePage.js');",
        'src/VenuePage.ts': `import { Map } from '@acme/ui-map-contracts/components';
export const VenuePage = ['venue page', Map];`,
      }),
      { combine: [base, leaflet] },
    );
    expect(firstLoad).not.toContain('leaflet map at');
    const page = chunks.find((code) => code.includes('venue page'));
    expect(page).not.toContain('leaflet map at');
    expect(chunks.some((code) => code.includes('leaflet map at'))).toBe(true);
  });
});

describe('A lazy component', () => {
  it('sits in its own chunk, outside the page that uses it', async () => {
    const { firstLoad, chunks } = await release(bindingApp(), {
      combine: [base, leaflet],
      lazy: ['Map'],
    });
    expect(firstLoad).not.toContain('leaflet map at');
    expect(chunks.some((code) => code.includes('leaflet map at'))).toBe(true);
  });
});

describe('Without the plugin', () => {
  it('a component says how to bind it', async () => {
    const { Button } = await import('../src/components.js');
    expect(() => renderToString(createElement(Button, null, 'Save'))).toThrow(
      /'Button' is not bound: add moderatoUi\(\)/,
    );
  });
});

describe('Under Vitest', () => {
  it('leaves the types file alone', async () => {
    vi.stubEnv('VITEST', 'true');
    const app = bindingApp({ 'src/ui.gen.ts': '// as committed' });
    await developmentPage(app, { combine: [base, leaflet] });
    expect(app.read('src/ui.gen.ts')).toBe('// as committed');
  });
});
