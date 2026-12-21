import { existsSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import type { PlopTypes } from '@turbo/gen';
import { describe, expect, it } from 'vitest';
import { registerModeratoGenerators } from '../src/index.js';

/** The generator an app registers, as plop would receive it. */
function generator(
  fixed?: Parameters<typeof registerModeratoGenerators>[1],
  destination = '/dest',
) {
  let config: PlopTypes.PlopGeneratorConfig | undefined;
  const plop = {
    setGenerator: (name: string, c: PlopTypes.PlopGeneratorConfig) => {
      if (name === 'moderato-feature') {
        config = c;
      }
    },
    getDestBasePath: () => destination,
  } as unknown as PlopTypes.NodePlopAPI;
  registerModeratoGenerators(plop, fixed);
  if (!config) {
    throw new Error('moderato-feature was not registered');
  }
  return config;
}

const register = (fixed?: Parameters<typeof registerModeratoGenerators>[1]) =>
  (generator(fixed).prompts as PlopTypes.PromptQuestion[]).map((p) => p.name);

describe('The moderato-feature generator', () => {
  it('asks for the name, directory, app, scope and version by default', () => {
    expect(register()).toEqual(['name', 'module', 'directory', 'app', 'scope', 'moderatoVersion']);
  });

  it('does not ask what the app fixed once: only the name is left', () => {
    expect(
      register({
        directory: 'src/web-features',
        scope: '@acme',
        app: 'Acme',
        module: 'Notes',
        moderatoVersion: '1.2.0',
      }),
    ).toEqual(['name']);
  });

  it("writes the locale files of the app's languages.json when the app fixes no languages", async () => {
    const app = mkdtempSync(join(tmpdir(), 'moderato-generators-'));
    try {
      writeFileSync(join(app, 'languages.json'), JSON.stringify({ base: 'fr', extra: ['en'] }));
      const { actions } = generator(
        {
          directory: 'src/web-features',
          scope: '@acme',
          app: 'Acme',
          module: 'Notes',
          moderatoVersion: '1.2.0',
        },
        app,
      );
      const action = (actions as PlopTypes.ActionType[])[0] as PlopTypes.CustomActionFunction;
      await action(
        { name: 'notes' },
        {} as PlopTypes.CustomActionConfig<string>,
        {} as PlopTypes.NodePlopAPI,
      );
      const locales = join(app, 'src/web-features/notes/src/locales');
      expect(
        ['fr.json', 'en.json', 'messages.gen.ts'].map((file) => existsSync(join(locales, file))),
      ).toEqual([true, true, true]);
      expect(existsSync(join(locales, 'nl.json'))).toBe(false);
    } finally {
      rmSync(app, { recursive: true, force: true });
    }
  });
});
