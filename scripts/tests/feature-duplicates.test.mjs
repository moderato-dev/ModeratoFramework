// What the frontend features of the sample (and the demo feature) may not repeat (react-frontend skill, architecture): a value two files
// need has one home (the feature's lib/, or the app's shared package), a badge tone per state sits in lib/<enum>Tone.ts, a pattern
// lives in the form schema only.
import { describe, test } from 'node:test';
import assert from 'node:assert/strict';
import { globSync, readFileSync } from 'node:fs';
import { join } from 'node:path';

const root = join(import.meta.dirname, '../..');
const files = ['samples/Ticketing/src/web-features/*/src/**/*.{ts,tsx}', 'src/web/features/*/src/**/*.{ts,tsx}']
  .flatMap((glob) => globSync(glob, { cwd: root }))
  .map((path) => path.replaceAll('\\', '/'))
  .filter((path) => !/\.(test|stories|gen)\.tsx?$/.test(path))
  .map((path) => ({ path, text: readFileSync(join(root, path), 'utf8') }));

const pathsWhere = (matches) => files.filter(matches).map(({ path }) => path);

describe('the frontend features', () => {
  test('are found', () => assert.ok(files.length > 20));

  test('declare a constant (number, text, pattern) in one file only', () => {
    const homes = new Map();
    for (const { path, text } of files) {
      for (const [, name, value] of text.matchAll(/^(?:export )?const (\w+) = (\d[\d_]*|'[^']*'|\/.+\/[a-z]*);/gm)) {
        const constant = `${name} = ${value}`;
        homes.set(constant, [...(homes.get(constant) ?? []), path]);
      }
    }
    assert.deepEqual([...homes].filter(([, paths]) => paths.length > 1), []);
  });

  test("import a text of the app's shared package instead of repeating it", () => {
    const shared = globSync('samples/Ticketing/src/web-shared/src/**/*.ts', { cwd: root })
      .flatMap((path) => [...readFileSync(join(root, path), 'utf8').matchAll(/^export const \w+ = ('[^']+');/gm)])
      .map(([, value]) => value);
    assert.ok(shared.length > 0);
    assert.deepEqual(pathsWhere(({ path, text }) => path.startsWith('samples/') && shared.some((value) => text.includes(value))), []);
  });

  test('keep a pattern in the form schema, not again on the field', () =>
    assert.deepEqual(pathsWhere(({ text }) => /\spattern=/.test(text)), []));

  test('map a state to a badge tone in lib/<enum>Tone.ts', () =>
    assert.deepEqual(pathsWhere(({ path, text }) => /Record<[^=]*, Tone>/.test(text) && !/\/lib\/\w+Tone\.ts$/.test(path)), []));
});
