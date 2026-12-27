import { mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import type { PlopTypes } from '@turbo/gen';
import { describe, expect, it } from 'vitest';
import { areasPath, registerModeratoGenerators, wireFeatureIntoAreas } from '../src/index.js';

const areas =
  '{ "all": ["src/web/app/"], "areas": { "@app": ["src/web/e2e/tests/home.spec.ts"] } }';
const feature = { kebab: 'customer-notes', directory: 'src/web/features' };

describe('Wiring a feature into the end-to-end areas', () => {
  it('a new feature gets its area tag, selected by its package and its spec file', () => {
    const wired = JSON.parse(wireFeatureIntoAreas(areas, feature)) as {
      areas: Record<string, string[]>;
    };

    expect(wired.areas['@customer-notes']).toEqual([
      'src/web/features/customer-notes/',
      'src/web/e2e/tests/customer-notes/',
    ]);
  });

  it('keeps the other areas and the paths every flow depends on', () => {
    const wired = JSON.parse(wireFeatureIntoAreas(areas, feature)) as {
      all: string[];
      areas: Record<string, string[]>;
    };

    expect(wired.all).toEqual(['src/web/app/']);
    expect(wired.areas['@app']).toEqual(['src/web/e2e/tests/home.spec.ts']);
  });

  it('leaves an area the developer already extended as it is', () => {
    const extended = JSON.stringify({ areas: { '@customer-notes': ['src/Notes/'] } });

    expect(JSON.parse(wireFeatureIntoAreas(extended, feature))).toEqual({
      areas: { '@customer-notes': ['src/Notes/'] },
    });
  });

  it('is part of the moderato-feature generator when the app has an areas.json', async () => {
    const app = mkdtempSync(join(tmpdir(), 'moderato-areas-'));
    try {
      mkdirSync(join(app, 'src/web/e2e'), { recursive: true });
      writeFileSync(join(app, areasPath), areas);
      let config: PlopTypes.PlopGeneratorConfig | undefined;
      const plop = {
        setGenerator: (_: string, c: PlopTypes.PlopGeneratorConfig) => (config = c),
        getDestBasePath: () => app,
      } as unknown as PlopTypes.NodePlopAPI;
      registerModeratoGenerators(plop, {
        directory: 'src/web/features',
        scope: '@acme',
        app: 'Acme',
        moderatoVersion: '1.2.0',
      });
      const action = (
        config!.actions as PlopTypes.ActionType[]
      )[0] as PlopTypes.CustomActionFunction;

      await action(
        { name: 'customer-notes', module: 'Notes' },
        {} as PlopTypes.CustomActionConfig<string>,
        {} as PlopTypes.NodePlopAPI,
      );

      expect(readFileSync(join(app, areasPath), 'utf8')).toContain('"@customer-notes"');
    } finally {
      rmSync(app, { recursive: true, force: true });
    }
  });
});
