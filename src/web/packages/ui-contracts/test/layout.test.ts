// @vitest-environment node
import { existsSync, globSync, readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';
import { contractNames } from '../src/index.js';
import { contractStories } from '../src/storybook.js';

const src = fileURLToPath(new URL('../src', import.meta.url));
const barrel = readFileSync(`${src}/index.ts`, 'utf8');
const folderOf = (name: string) => globSync(`*/${name}/${name}.contract.ts`, { cwd: src });

describe('Every contract', () => {
  it.each(contractNames)(
    '%s has its own folder with the contract, exported by the barrel',
    (name) => {
      const [file] = folderOf(name);
      expect(file).toBeDefined();
      expect(barrel).toContain(`export * from './${file!.replace(/\.ts$/, '.js')}';`);
    },
  );
});

describe('contractStories()', () => {
  const entry = contractStories();

  it('points at the folder of the package it ships in, with a fixed pattern', () => {
    expect(entry).toEqual({ directory: src, files: '**/*.stories.tsx', titlePrefix: 'Contracts' });
  });

  it('finds the stories next to their contracts', () => {
    const stories = globSync(entry.files, { cwd: entry.directory });
    expect(stories.length).toBeGreaterThanOrEqual(20);
    for (const story of stories) {
      const folder = story.replace(/[^/]+$/, '');
      expect(globSync(`${folder}*.contract.ts`, { cwd: entry.directory })).toHaveLength(1);
    }
  });

  it('ships the stories in the package build', () => {
    const pkg = JSON.parse(readFileSync(new URL('../package.json', import.meta.url), 'utf8')) as {
      exports: Record<string, unknown>;
      scripts: { build: string };
    };
    expect(pkg.exports['./storybook']).toBeDefined();
    expect(pkg.scripts.build).toContain('copy-stories');
    expect(existsSync(new URL('../copy-stories.mjs', import.meta.url))).toBe(true);
  });
});
