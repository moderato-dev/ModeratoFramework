import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { isAbsolute } from 'node:path';
import { existsSync } from 'node:fs';
import { join } from 'node:path';
import { repoRoot, toPosix, relPosix } from '../lib/paths.mjs';

describe('toPosix', () => {
  test('converts Windows separators to forward slashes', () => assert.equal(toPosix('claude\\plugins\\x\\SKILL.md'), 'claude/plugins/x/SKILL.md'));
  test('leaves POSIX paths untouched', () => assert.equal(toPosix('docs/adr/0001-a.md'), 'docs/adr/0001-a.md'));
});

describe('relPosix', () => {
  test('returns a root-relative path with forward slashes', () => {
    const root = join('base', 'repo');
    assert.equal(relPosix(root, join(root, 'docs', 'adr', 'README.md')), 'docs/adr/README.md');
  });
});

describe('repoRoot', () => {
  test('resolves to a real absolute filesystem path, not a URL pathname', () => {
    const root = repoRoot(new URL('../x.mjs', import.meta.url).href);
    assert.ok(isAbsolute(root));
    assert.ok(!/^[\\/][A-Za-z]:/.test(root), `unexpected leading slash before drive: ${root}`);
    assert.ok(existsSync(join(root, 'version.json')));
  });
});
