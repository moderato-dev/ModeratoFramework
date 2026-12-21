// @vitest-environment node
import { mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { createRequire } from 'node:module';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { afterAll, describe, expect, it } from 'vitest';
import type { renderFeature, writeFeature } from '../src/index.js';

const require = createRequire(import.meta.url);
const entry = fileURLToPath(new URL('../src/index.ts', import.meta.url));

describe('The generators as `turbo gen` loads them (bundled into CommonJS, so import.meta.url is empty)', () => {
  const directory = mkdtempSync(join(tmpdir(), 'moderato-turbo-gen-'));
  afterAll(() => {
    rmSync(directory, { recursive: true, force: true });
  });

  it('render a feature', async () => {
    // The same bundling @turbo/gen does with the generator config (its own esbuild).
    const { build } = createRequire(require.resolve('@turbo/gen/package.json'))('esbuild') as {
      build: (options: Record<string, unknown>) => Promise<unknown>;
    };
    const outfile = join(directory, 'generators.cjs');
    await build({
      entryPoints: [entry],
      outfile,
      bundle: true,
      format: 'cjs',
      platform: 'node',
      logLevel: 'silent',
    });
    const bundled = require(outfile) as { renderFeature: typeof renderFeature };
    const options = {
      name: 'products',
      scope: '@acme',
      app: 'Acme',
      module: 'Catalog',
      moderatoVersion: '0.1.0',
    };
    const feature = await bundled.renderFeature(options);
    expect(Object.keys(feature.files)).toContain('src/queries.ts');
    expect(readFileSync(outfile, 'utf8')).not.toContain('orval');
  }, 60_000);

  it("write a feature formatted with the app's Prettier", async () => {
    const bundled = require(join(directory, 'generators.cjs')) as {
      writeFeature: typeof writeFeature;
    };
    // Inside the repository: the app's Prettier resolves from the parent directory.
    const parent = mkdtempSync(fileURLToPath(new URL('./.bundle-', import.meta.url)));
    try {
      const root = await bundled.writeFeature(
        parent,
        {
          name: 'customer-loyalty-notes',
          scope: '@acme',
          app: 'Acme',
          module: 'CustomerLoyalty',
          moderatoVersion: '0.1.0',
        },
        () => false,
      );
      expect(readFileSync(join(root, 'tsconfig.json'), 'utf8')).toContain('"include": ["src"');
    } finally {
      rmSync(parent, { recursive: true, force: true });
    }
  }, 60_000);
});
