import { test, describe, before, after } from 'node:test';
import assert from 'node:assert/strict';
import { mkdtempSync, mkdirSync, writeFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { jsManifests, moderatoPackages, tarballName, withManifestVersion } from '../lib/jspackages.mjs';

describe('jsManifests', () => {
  let dir;
  before(() => {
    dir = mkdtempSync(join(tmpdir(), 'jspackages-'));
    for (const p of ['packages/shell', 'features/demo', 'apps/web']) {
      mkdirSync(join(dir, 'src', 'js', p), { recursive: true });
      writeFileSync(join(dir, 'src', 'js', p, 'package.json'), '{}');
    }
    mkdirSync(join(dir, 'src', 'js', 'packages', 'no-manifest'));
  });
  after(() => rmSync(dir, { recursive: true, force: true }));

  test('lists the manifest of every package, feature and app, and nothing else', () =>
    assert.deepEqual(jsManifests(dir), [
      'src/js/packages/shell/package.json',
      'src/js/features/demo/package.json',
      'src/js/apps/web/package.json',
    ]));
  test('a repo without src/js has none', () => assert.deepEqual(jsManifests(join(dir, 'nowhere')), []));
});

describe('withManifestVersion', () => {
  test('replaces the package version and leaves the rest byte for byte', () => {
    const text = '{\n  "name": "@moderato-dev/x",\n  "version": "0.1.0",\n  "files": ["dist"],\n  "dependencies": { "a": "version" }\n}\n';
    assert.equal(withManifestVersion(text, '0.2.0'), text.replace('0.1.0', '0.2.0'));
  });
  test('does not touch a dependency named version', () =>
    assert.equal(withManifestVersion('{ "dependencies": { "version": "1.0.0" } }', '9.9.9'), '{ "dependencies": { "version": "1.0.0" } }'));
});

describe('moderatoPackages', () => {
  const manifests = {
    'src/js/packages/api/package.json': { name: '@moderato-dev/api', version: '0.1.0' },
    'src/js/packages/shell/package.json': { name: '@moderato-dev/shell', version: '0.1.0' },
    'src/js/features/demo/package.json': { name: '@app/features-demo', version: '0.1.0', private: true },
    'src/js/apps/web/package.json': { name: '@moderato-dev/internal', version: '0.1.0', private: true },
  };
  let dir;
  before(() => {
    dir = mkdtempSync(join(tmpdir(), 'moderato-packages-'));
    for (const manifest of Object.keys(manifests)) {
      mkdirSync(join(dir, manifest, '..'), { recursive: true });
      writeFileSync(join(dir, manifest), '{}');
    }
  });
  after(() => rmSync(dir, { recursive: true, force: true }));

  test('are the non-private @moderato-dev/* packages, sorted by name', () =>
    assert.deepEqual(moderatoPackages(dir, (m) => manifests[m]).map((p) => [p.name, p.dir]), [
      ['@moderato-dev/api', 'src/js/packages/api'],
      ['@moderato-dev/shell', 'src/js/packages/shell'],
    ]));
  test('get the tarball name pnpm pack gives them', () =>
    assert.equal(tarballName('@moderato-dev/ui-tailwind', '0.1.0'), 'moderato-dev-ui-tailwind-0.1.0.tgz'));
});
