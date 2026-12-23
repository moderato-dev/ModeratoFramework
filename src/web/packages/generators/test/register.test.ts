import { existsSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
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

const register = (fixed?: Parameters<typeof registerModeratoGenerators>[1], destination?: string) =>
  (generator(fixed, destination).prompts as PlopTypes.PromptQuestion[]).map((p) => p.name);

const runAction = (config: PlopTypes.PlopGeneratorConfig, answers: Record<string, string>) =>
  ((config.actions as PlopTypes.ActionType[])[0] as PlopTypes.CustomActionFunction)(
    answers,
    {} as PlopTypes.CustomActionConfig<string>,
    {} as PlopTypes.NodePlopAPI,
  );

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

  it('takes the version the app pins its generators at, without asking for it (#195)', async () => {
    const app = mkdtempSync(join(tmpdir(), 'moderato-generators-'));
    try {
      writeFileSync(
        join(app, 'package.json'),
        JSON.stringify({ devDependencies: { '@moderato-dev/generators': '0.3.0-preview.4' } }),
      );
      const fixed = { directory: 'src/web-features', scope: '@acme', app: 'Acme', module: 'Notes' };
      expect(register(fixed, app)).toEqual(['name']);

      await runAction(generator({ ...fixed, directory: 'features' }, app), {
        name: 'notes',
      });
      const feature = JSON.parse(
        readFileSync(join(app, 'features/notes/package.json'), 'utf8'),
      ) as { peerDependencies: Record<string, string> };
      expect(feature.peerDependencies['@moderato-dev/shell']).toBe('0.3.0-preview.4');
    } finally {
      rmSync(app, { recursive: true, force: true });
    }
  });

  it('suggests no version when the app pins none: a made-up one may not exist (#195)', () => {
    const question = (generator().prompts as PlopTypes.PromptQuestion[]).find(
      (p) => p.name === 'moderatoVersion',
    );
    expect(question?.default).toBeUndefined();
    expect(question?.validate?.('')).toMatch(/version/);
    expect(question?.validate?.('0.1.0')).toBe(true);
  });

  it("writes the locale files of the app's languages.json when the app fixes no languages", async () => {
    const app = mkdtempSync(join(tmpdir(), 'moderato-generators-'));
    try {
      writeFileSync(join(app, 'languages.json'), JSON.stringify({ base: 'fr', extra: ['en'] }));
      const config = generator(
        {
          directory: 'src/web-features',
          scope: '@acme',
          app: 'Acme',
          module: 'Notes',
          moderatoVersion: '1.2.0',
        },
        app,
      );
      await runAction(config, { name: 'notes' });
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
