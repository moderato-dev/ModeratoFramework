import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { join, dirname } from 'node:path';
import { globalPackagesFolder, moderatoCacheEntries, staleSmokeOutputs, LOCAL_PACKAGES, packagesToSeed } from '../lib/nuget.mjs';

const repo = join(dirname(fileURLToPath(import.meta.url)), '..', '..');

describe('globalPackagesFolder', () => {
  test('reads the folder from `dotnet nuget locals global-packages --list` on Windows', () =>
    assert.equal(globalPackagesFolder('global-packages: C:\\Users\\me\\.nuget\\packages\\\r\n'), 'C:\\Users\\me\\.nuget\\packages\\'));
  test('reads the folder on Linux', () => assert.equal(globalPackagesFolder('global-packages: /home/me/.nuget/packages/\n'), '/home/me/.nuget/packages/'));
  test('fails loudly when the output has an unexpected shape', () => assert.throws(() => globalPackagesFolder('nothing useful'), /global-packages/));
});

describe('moderatoCacheEntries', () => {
  test('selects only Moderato package folders, case-insensitively', () =>
    assert.deepEqual(moderatoCacheEntries(['moderato.sdk', 'Moderato.Results', 'xunit.v3', 'moderatox', 'not.moderato.x']), ['moderato.sdk', 'Moderato.Results']));
});

describe('staleSmokeOutputs', () => {
  test('lists build output and lock files that pin the previous local pack', () =>
    assert.deepEqual(staleSmokeOutputs(['Smoke/Smoke.csproj', 'Smoke/packages.lock.json', 'Smoke/obj/project.assets.json', 'Smoke/bin/Debug/x.dll', 'Smoke/Class.cs']),
      ['Smoke/packages.lock.json', 'Smoke/obj', 'Smoke/bin']));
});

describe('local packs never reach the shared global packages folder', () => {
  test('the isolated packages folder sits next to the local feed', () => assert.equal(LOCAL_PACKAGES, '.nuget-local-packages'));
  for (const [config, feed] of [['tests/PackSmoke/nuget.config', '../../.nuget-local'], ['samples/Ticketing/nuget.config', '../../.nuget-local'], ['templates/app/nuget.config', 'LOCAL_FEED_PATH']]) {
    test(`${config} extracts packages of the local feed into ${feed}-packages`, () => {
      const xml = readFileSync(join(repo, config), 'utf8');
      assert.match(xml, new RegExp(`<add key="moderato" value="${feed.replace(/[.]/g, '\\.')}" />`));
      assert.match(xml, new RegExp(`<add key="globalPackagesFolder" value="${feed.replace(/[.]/g, '\\.')}-packages" />`));
    });
  }
});

describe('packagesToSeed', () => {
  test('hard-links third-party package versions the isolated folder lacks, never Moderato packages', () =>
    assert.deepEqual(packagesToSeed(['xunit.v3/3.0.0', 'xunit.v3/3.1.0', 'moderato.sdk/0.1.0', 'polly/8.0.0'], ['xunit.v3/3.0.0']),
      ['xunit.v3/3.1.0', 'polly/8.0.0']));
});
