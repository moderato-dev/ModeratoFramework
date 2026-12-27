// A migration shows its order in its names: M_<yyyyMMdd>_<nnnn>_<Name>, the same number as [Migration(yyyy_MM_dd_nnnn)],
// in a Migrations folder beside the module's marker class. Covers the framework modules, Banking, Ticketing and the module template.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { basename, dirname, join } from 'node:path';
import { repoRoot } from '../lib/paths.mjs';
import { walk } from '../lib/walk.mjs';

const root = join(repoRoot(import.meta.url), '..');
const migrations = ['src/dotnet', 'samples/Ticketing/src', 'tests/Banking/src', 'templates/module/src']
  .flatMap((dir) => walk(join(root, dir), { skip: ['bin', 'obj', 'node_modules'] }).map((file) => `${dir}/${file}`))
  .filter((file) => file.endsWith('.cs'))
  .map((file) => ({ file, text: readFileSync(join(root, file), 'utf8') }))
  .filter(({ text }) => /^\[Migration\(\d{4}_\d{2}_\d{2}_\d{4}/m.test(text));

test('the migrations are found in every place that holds them', () => {
  assert.ok(migrations.length > 50);
  for (const part of ['Modules/Identity', 'Core/Moderato.Migrations', 'samples/Ticketing/src/Catalog', 'tests/Banking', 'templates/module'])
    assert.ok(migrations.some(({ file }) => file.includes(part)), part);
});

test('every migration class and file is named after its version attribute', () => {
  const wrong = migrations.filter(({ file, text }) => {
    const [, y, m, d, n] = text.match(/^\[Migration\((\d{4})_(\d{2})_(\d{2})_(\d{4})/m);
    const cls = text.match(/^(?:public|internal)[a-z ]* class (\w+)/m)?.[1];
    return !cls?.startsWith(`M_${y}${m}${d}_${n}_`) || basename(file) !== `${cls}.cs`;
  });
  assert.deepEqual(wrong.map(({ file }) => file), []);
});

test('every migration lies in a Migrations folder and namespace', () => {
  const wrong = migrations.filter(({ file, text }) => basename(dirname(file)) !== 'Migrations' || !/^namespace [\w.]+\.Migrations;/m.test(text));
  assert.deepEqual(wrong.map(({ file }) => file), []);
});
