import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { cpSync, mkdirSync, mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { fileURLToPath } from 'node:url';
import { join, dirname } from 'node:path';
import { sameIgnoringEol, matchEol } from '../lib/frontmatter.mjs';

const scripts = join(dirname(fileURLToPath(import.meta.url)), '..');
const run = (name, ...args) => execFileSync(process.execPath, [join(scripts, name), ...args], { encoding: 'utf8', stdio: 'pipe' });

describe('line-ending tolerance', () => {
  test('texts differing only by CRLF vs LF count as the same', () => assert.ok(sameIgnoringEol('a\r\nb\n', 'a\nb\n')));
  test('texts with different content are not the same', () => assert.ok(!sameIgnoringEol('a\n', 'b\n')));
  test('matchEol rewrites generated LF text into the existing file style', () => assert.equal(matchEol('a\nb\n', 'x\r\ny\r\n'), 'a\r\nb\r\n'));
  test('matchEol keeps LF when the existing file is LF or absent', () => assert.equal(matchEol('a\nb\n', ''), 'a\nb\n'));
});

describe('entry points run on this platform', () => {
  test('sync-version --check starts and does not crash on a path error', () => {
    try { run('sync-version.mjs', '--check'); } catch (e) { assert.ok(!/ENOENT|Cannot find/.test(e.stderr), e.stderr); }
  });
  test('build-llms-txt --check does not crash on a path error', () => {
    try { run('build-llms-txt.mjs', '--check'); } catch (e) { assert.ok(!/ENOENT|Cannot find/.test(e.stderr), e.stderr); }
  });
  test('new-package without a name prints the usage and fails', () => {
    assert.throws(() => run('new-package.mjs'), (e) => /Usage/.test(e.stderr) && e.status === 1);
  });
  test('new-package writes a package into a repo once and then has nothing to do (temporary copy, never the real repo)', () => {
    const repo = mkdtempSync(join(tmpdir(), 'new-package-'));
    try {
      const real = join(scripts, '..');
      for (const file of ['Moderato.slnx', 'src/dotnet/Moderato.Sdk/Sdk/Sdk.props', 'claude/plugins/moderato-dotnet/skills/packages/references/_template.md']) {
        mkdirSync(join(repo, file, '..'), { recursive: true });
        cpSync(join(real, file), join(repo, file));
      }
      const create = () => execFileSync(process.execPath, [join(scripts, 'new-package.mjs'), 'Results'], { encoding: 'utf8', env: { ...process.env, MODERATO_REPO_ROOT: repo } });
      assert.match(create(), /Written:/);
      assert.match(create(), /Moderato\.Results: nothing to do/);
    } finally { rmSync(repo, { recursive: true, force: true }); }
  });
  test('committed llms.txt contains only POSIX link targets', () => {
    const txt = readFileSync(join(scripts, '..', 'llms.txt'), 'utf8');
    assert.ok(!/\]\([^)]*\\/.test(txt));
  });
});
