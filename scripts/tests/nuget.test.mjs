import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { globalPackagesFolder, moderatoCacheEntries, staleSmokeOutputs } from '../lib/nuget.mjs';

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
