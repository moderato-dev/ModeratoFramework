// @vitest-environment node
import { mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { createRequire } from 'node:module';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { afterAll, describe, expect, it } from 'vitest';
import type { renderFeature } from '../src/index.js';

const require = createRequire(import.meta.url);
const entry = fileURLToPath(new URL('../src/index.ts', import.meta.url));

describe('The generators as `turbo gen` loads them (bundled into CommonJS, so import.meta.url is empty)', () => {
  const directory = mkdtempSync(join(tmpdir(), 'moderato-turbo-gen-'));
  afterAll(() => {
    rmSync(directory, { recursive: true, force: true });
  });

  it('render a feature, orval included', async () => {
    // The same bundling @turbo/gen does with the generator config (its own esbuild).
    const { build } = createRequire(require.resolve('@turbo/gen/package.json'))('esbuild') as {
      build: (options: Record<string, unknown>) => Promise<unknown>;
    };
    const outfile = join(directory, 'generators.cjs');
    await build({ entryPoints: [entry], outfile, bundle: true, format: 'cjs', platform: 'node', logLevel: 'silent' });
    const bundled = require(outfile) as { renderFeature: typeof renderFeature };
    const options = { name: 'products', scope: '@acme', app: 'Acme', module: 'Catalog', moderatoVersion: '0.1.0' };
    const feature = await bundled.renderFeature(options);
    // orval stays outside the bundle: it is loaded natively from the app.
    expect(readFileSync(outfile, 'utf8')).not.toContain('typedoc/package.json');
    expect(Object.keys(feature.files)).toContain('src/api/generated/index.ts');
  }, 60_000);
});
