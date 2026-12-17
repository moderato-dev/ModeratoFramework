import type { PlopTypes } from '@turbo/gen';
import { describe, expect, it } from 'vitest';
import { registerModeratoGenerators } from '../src/index.js';

/** The generator an app registers, as plop would receive it. */
function register(fixed?: Parameters<typeof registerModeratoGenerators>[1]) {
  let config: PlopTypes.PlopGeneratorConfig | undefined;
  const plop = {
    setGenerator: (name: string, c: PlopTypes.PlopGeneratorConfig) => {
      if (name === 'moderato-feature') config = c;
    },
    getDestBasePath: () => '/dest',
  } as unknown as PlopTypes.NodePlopAPI;
  registerModeratoGenerators(plop, fixed);
  if (!config) throw new Error('moderato-feature was not registered');
  return (config.prompts as PlopTypes.PromptQuestion[]).map((p) => p.name);
}

describe('The moderato-feature generator', () => {
  it('asks for the name, directory, scope and version by default', () => {
    expect(register()).toEqual(['name', 'directory', 'scope', 'moderatoVersion']);
  });

  it('does not ask what the app fixed once: only the name is left', () => {
    expect(register({ directory: 'src/js/features', scope: '@acme', moderatoVersion: '1.2.0' })).toEqual(['name']);
  });
});
