import { existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import type { PlopTypes } from '@turbo/gen';
import { describe, expect, it } from 'vitest';
import {
  areasPath,
  featureE2e,
  registerModeratoGenerators,
  writeFeatureE2e,
} from '../src/index.js';

const options = { name: 'customer-notes' };

describe('The end-to-end folder of a feature', () => {
  const files = featureE2e(options);

  it('is a spec, its actions and one page object per page', () => {
    expect(Object.keys(files).sort()).toEqual([
      'src/web/e2e/tests/customer-notes/actions.ts',
      'src/web/e2e/tests/customer-notes/customer-notes.spec.ts',
      'src/web/e2e/tests/customer-notes/pages/CustomerNotesDetailPage.ts',
      'src/web/e2e/tests/customer-notes/pages/CustomerNotesListPage.ts',
    ]);
  });

  it('tags its flows with the area of the feature', () => {
    expect(files['src/web/e2e/tests/customer-notes/customer-notes.spec.ts']).toContain(
      "{ tag: '@customer-notes' }",
    );
  });

  it('opens the app through the shared sign-in, so it fits an app with and without sign-in', () => {
    expect(files['src/web/e2e/tests/customer-notes/actions.ts']).toContain(
      "from '../shared/sign-in.js'",
    );
    expect(files['src/web/e2e/tests/customer-notes/actions.ts']).toContain(
      "openTheApp(page, '/customer-notes')",
    );
  });

  it('locates by role or test id, never by translated text', () => {
    for (const content of Object.values(files)) {
      expect(content).not.toMatch(/getByText|getByLabel|name: '/);
    }
    expect(files['src/web/e2e/tests/customer-notes/pages/CustomerNotesListPage.ts']).toContain(
      "getByRole('grid')",
    );
  });

  it('is written once, beside the other features, and never overwrites', () => {
    const app = mkdtempSync(join(tmpdir(), 'moderato-e2e-'));
    try {
      mkdirSync(join(app, 'src/web/e2e/tests'), { recursive: true });

      expect(writeFeatureE2e(app, options)).toBe(true);
      writeFileSync(join(app, 'src/web/e2e/tests/customer-notes/actions.ts'), '// mine');

      expect(writeFeatureE2e(app, options)).toBe(false);
      expect(readFileSync(join(app, 'src/web/e2e/tests/customer-notes/actions.ts'), 'utf8')).toBe(
        '// mine',
      );
    } finally {
      rmSync(app, { recursive: true, force: true });
    }
  });

  it('is not written in an app without end-to-end tests', () => {
    const app = mkdtempSync(join(tmpdir(), 'moderato-e2e-'));
    try {
      expect(writeFeatureE2e(app, options)).toBe(false);
      expect(existsSync(join(app, 'src/web/e2e'))).toBe(false);
    } finally {
      rmSync(app, { recursive: true, force: true });
    }
  });

  it('is part of the moderato-feature generator, with the areas.json entry', async () => {
    const app = mkdtempSync(join(tmpdir(), 'moderato-e2e-'));
    try {
      mkdirSync(join(app, 'src/web/e2e/tests'), { recursive: true });
      writeFileSync(join(app, areasPath), '{ "areas": {} }');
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

      expect(existsSync(join(app, 'src/web/e2e/tests/customer-notes/customer-notes.spec.ts'))).toBe(
        true,
      );
      expect(readFileSync(join(app, areasPath), 'utf8')).toContain(
        '"src/web/e2e/tests/customer-notes/"',
      );
    } finally {
      rmSync(app, { recursive: true, force: true });
    }
  });
});
