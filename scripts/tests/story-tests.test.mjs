import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { globSync, readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { repoRoot } from '../lib/paths.mjs';
import { jsManifests } from '../lib/jspackages.mjs';
import { storyGaps, imagePath } from '../lib/story-tests.mjs';

const root = join(repoRoot(import.meta.url), '..');
const read = (path) => readFileSync(join(root, path), 'utf8');

const contracts = { folder: 'ui-map-contracts', name: '@moderato-dev/ui-map-contracts', stories: 2, scripts: {}, storybook: '' };
const implementation = {
  folder: 'ui-map', name: '@moderato-dev/ui-map', stories: 0, scripts: { 'test:stories': 'vitest run' },
  storybook: "stories: [contractStories({ relativeTo: import.meta.dirname, components: import.meta.resolve('@moderato-dev/ui-map-contracts/components') })]",
};

describe('storyGaps names every package whose stories no browser check runs', () => {
  test('an implementation that renders the stories of its contract package covers both', () =>
    assert.deepEqual(storyGaps([contracts, implementation]), []));
  test('a contract package without an implementation that renders its stories', () =>
    assert.match(storyGaps([contracts])[0], /ui-map-contracts.*no Storybook/));
  test('an implementation that renders them without the test:stories script', () =>
    assert.match(storyGaps([contracts, { ...implementation, scripts: {} }])[0], /ui-map-contracts/));
  test('a package outside src/web/packages/ui-*, which CI would not check', () =>
    assert.match(storyGaps([{ ...implementation, folder: 'maps', stories: 1 }])[0], /ui-\*/));
});

test('every story of this repository runs in the browser checks, those of UI modules included', () => {
  const packages = jsManifests(root).map((manifest) => {
    const dir = dirname(manifest);
    const json = JSON.parse(read(manifest));
    return {
      folder: dir.split('/').pop(), name: json.name, scripts: json.scripts ?? {},
      stories: globSync('{src,.storybook,test}/**/*.stories.{ts,tsx}', { cwd: join(root, dir) }).length,
      storybook: globSync('.storybook/main.ts', { cwd: join(root, dir) }).map((file) => read(join(dir, file))).join(''),
    };
  });
  assert.ok(packages.some(({ stories }) => stories > 0));
  assert.deepEqual(storyGaps(packages), []);
});

test('imagePath finds the approved image of an actual one: same scheme and story', () =>
  assert.equal(imagePath('ui-tailwind/test-results/stories/dark/actions-button--primary-actual.png'), 'ui-tailwind/screenshots/dark/actions-button--primary.png'));

test('CI runs the documented command and keeps the images of a changed look', () => {
  const job = read('.github/workflows/ci.yml').split(/^ {2}(?=[\w-]+:$)/m).find((text) => text.startsWith('stories:'));
  assert.ok(job, 'ci.yml has a job "stories"');
  assert.match(job, /needs\.changes\.outputs\.stories == 'true'/);
  assert.match(job, /run: node scripts\/story-tests\.mjs$/m);
  assert.match(job, /if: failure\(\)[\s\S]*upload-artifact[\s\S]*test-results\/stories/);
  assert.match(read('.github/workflows/ci.yml'), /^ {4}needs: \[.*\bstories\b.*\]$/m);
});
