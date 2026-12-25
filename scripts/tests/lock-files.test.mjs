import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { join, resolve } from 'node:path';
import { repoRoot } from '../lib/paths.mjs';

const root = join(repoRoot(import.meta.url), '..');
const require = createRequire(import.meta.url);

/** Lines of a lock file with an absolute path: `file:`/`link:` to a root or drive, or a home folder. */
const machinePaths = (text) =>
  text.split(/\r?\n/).flatMap((line, i) => (/\b(?:file|link):(?:\/|[A-Za-z]:[\\/])|(?<![\w.:/-])\/(?:home|Users|root)\/|\b[A-Za-z]:[\\/]+Users\b/.test(line) ? [i + 1] : []));

describe('machinePaths', () => {
  for (const path of ['file:/home/me/x.tgz', 'file:///home/me/x.tgz', 'file:C:/src/x.tgz', 'link:/srv/x', '"/Users/me/x"', '"C:\\\\Users\\\\me"'])
    test(`finds ${path}`, () => assert.deepEqual(machinePaths(`a: 1\nb: ${path}`), [2]));
  for (const path of ['file:../../.npm-local/x.tgz', 'link:../api', 'https://example.com/home/x.tgz'])
    test(`allows ${path}`, () => assert.deepEqual(machinePaths(`b: ${path}`), []));
});

describe('committed lock files', () => {
  const files = execFileSync('git', ['ls-files', '*pnpm-lock.yaml', '*packages.lock.json'], { cwd: root, encoding: 'utf8' }).split('\n').filter(Boolean);
  test('are found', () => assert.ok(files.includes('samples/Ticketing/pnpm-lock.yaml')));
  test('have no paths of one machine (#474)', () =>
    assert.deepEqual(files.flatMap((file) => machinePaths(readFileSync(join(root, file), 'utf8')).map((line) => `${file}:${line}`)), []));
});

describe('the pnpm hook of the sample', () => {
  const { hooks } = require(join(root, 'samples/Ticketing/.pnpmfile.cjs'));
  const written = (peerDependencies) => hooks.afterAllResolved({ packages: { shell: { peerDependencies }, react: {} } }).packages.shell.peerDependencies;

  test('makes the path of a local pack relative to the lock file', () =>
    assert.deepEqual(written({ '@moderato-dev/api': `file:${resolve(root, '.npm-local/api.tgz')}` }), { '@moderato-dev/api': 'file:../../.npm-local/api.tgz' }));
  test('keeps versions and relative paths', () =>
    assert.deepEqual(written({ react: '^19.0.0', api: 'file:../../.npm-local/api.tgz' }), { react: '^19.0.0', api: 'file:../../.npm-local/api.tgz' }));
});
