import { mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { check } from 'prettier';
import { afterAll, describe, expect, it } from 'vitest';
import { featureE2e, writeFeature } from '../src/index.js';

// Inside the repository, so the app's Prettier (and its config in package.json) resolves as in a real app.
const parent = mkdtempSync(fileURLToPath(new URL('./.format-', import.meta.url)));
const appPrettier = { printWidth: 100, singleQuote: true };
const formattable = /\.(ts|tsx|js|mjs|json|css|md)$/;

afterAll(() => {
  rmSync(parent, { recursive: true, force: true });
});

async function unformatted(files: Record<string, string>): Promise<string[]> {
  const failed: string[] = [];
  for (const [path, content] of Object.entries(files)) {
    if (!formattable.test(path) || path.endsWith('.gen.ts')) {
      continue;
    }
    if (!(await check(content, { ...appPrettier, filepath: path }))) {
      failed.push(path);
    }
  }
  return failed;
}

describe('Generated code', () => {
  it('is written formatted as the app formats it, whatever the feature name', async () => {
    const root = await writeFeature(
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
    const files = ['src/index.ts', 'src/routes.ts', 'src/queries.ts', 'tsconfig.json'];
    const written = Object.fromEntries(files.map((f) => [f, readFileSync(join(root, f), 'utf8')]));
    expect(await unformatted(written)).toEqual([]);
  });

  it('formats its end-to-end folder as the app formats it', async () => {
    expect(await unformatted(featureE2e({ name: 'customer-notes' }))).toEqual([]);
  });
});
