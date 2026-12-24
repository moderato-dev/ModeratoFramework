// @vitest-environment node
import { existsSync, globSync, readdirSync, readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';
import { contractNames } from '../src/index.js';
import { contractStories } from '../src/storybook.js';

const src = fileURLToPath(new URL('../src', import.meta.url));
const barrel = readFileSync(`${src}/index.ts`, 'utf8');
const folderOf = (name: string) => globSync(`*/${name}/${name}.contract.ts`, { cwd: src });
const families = [
  'actions',
  'fields',
  'form',
  'overlays',
  'navigation',
  'data',
  'feedback',
  'layout',
];

describe('Component folders', () => {
  it.each(contractNames)('%s sits in a family folder: src/<family>/<Name>/', (name) => {
    const [file] = folderOf(name);
    expect(families).toContain(file?.split('/')[0]);
  });

  it('use only the families (vite/ is the plugin), no atomic levels or other groupings', () => {
    const folders = readdirSync(src, { withFileTypes: true }).filter(
      (entry) => entry.isDirectory() && entry.name !== 'vite',
    );
    expect(folders.map((folder) => folder.name).sort()).toEqual([...families].sort());
  });

  it.each(families)('%s/ holds component folders and shared contract types only', (family) => {
    const loose = globSync(`${family}/*.*`, { cwd: src });
    expect(loose.filter((file) => !file.endsWith('.contract.ts'))).toEqual([]);
  });
});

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

  it('points at another contract package from its components entry', () => {
    const components = 'file:///repo/ui-map-contracts/dist/components.js';
    expect(contractStories({ components }).directory).toBe('/repo/ui-map-contracts/dist');
  });

  it('gives a folder relative to .storybook, for the Vitest add-on', () => {
    const { directory } = contractStories({ relativeTo: `${src}/../../ui-map/.storybook` });
    expect(directory).toBe('../../ui-contracts/src');
  });

  it('finds the stories next to their contracts, and the generated docs page of each', () => {
    const all = globSync(entry.files, { cwd: entry.directory });
    const stories = all.filter((story) => story !== 'Docs.gen.stories.tsx');
    expect(stories).toHaveLength(all.length - 1);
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
