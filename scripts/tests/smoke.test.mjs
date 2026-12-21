import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { existsSync, mkdirSync, mkdtempSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { isolatedDotnetEnv, removeWorkFolder } from '../lib/smoke.mjs';

describe('isolatedDotnetEnv', () => {
  test('turns MSBuild node reuse off, so no build node outlives the smoke and writes into its temp folder (#313)', () => {
    const env = isolatedDotnetEnv({ PATH: '/bin' }, { DOTNET_CLI_HOME: '/w/cli-home' });
    assert.equal(env.MSBUILDDISABLENODEREUSE, '1');
    assert.equal(env.DOTNET_CLI_HOME, '/w/cli-home');
    assert.equal(env.PATH, '/bin');
  });
  test('keeps node reuse off even when the caller environment turns it on', () =>
    assert.equal(isolatedDotnetEnv({ MSBUILDDISABLENODEREUSE: '0' }, {}).MSBUILDDISABLENODEREUSE, '1'));
});

describe('removeWorkFolder', () => {
  test('removes the folder and reports success', () => {
    const work = mkdtempSync(join(tmpdir(), 'moderato-smoke-test-'));
    mkdirSync(join(work, 'a', 'b'), { recursive: true });
    writeFileSync(join(work, 'a', 'b', 'f.txt'), 'x');
    assert.equal(removeWorkFolder(work, () => {}), true);
    assert.equal(existsSync(work), false);
  });
  test('a failed cleanup warns and returns false instead of throwing: a passed gate stays passed', () => {
    const warnings = [];
    const failing = () => { throw Object.assign(new Error('directory not empty'), { code: 'ENOTEMPTY' }); };
    assert.equal(removeWorkFolder('/tmp/x', (m) => warnings.push(m), failing), false);
    assert.match(warnings[0], /\/tmp\/x.*ENOTEMPTY/);
  });
});
