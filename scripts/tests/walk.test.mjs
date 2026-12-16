import { test, describe, before, after } from 'node:test';
import assert from 'node:assert/strict';
import { mkdtempSync, mkdirSync, writeFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { walk } from '../lib/walk.mjs';
import { isReference, isAdr, isSizeLimitedReference } from '../lib/classify.mjs';

describe('walk', () => {
  let dir;
  before(() => {
    dir = mkdtempSync(join(tmpdir(), 'walk-'));
    mkdirSync(join(dir, 'a', 'b'), { recursive: true });
    mkdirSync(join(dir, 'node_modules'));
    writeFileSync(join(dir, 'a', 'b', 'x.md'), '');
    writeFileSync(join(dir, 'top.md'), '');
    writeFileSync(join(dir, 'node_modules', 'skip.md'), '');
    mkdirSync(join(dir, '.claude', 'worktrees', 'agent-1'), { recursive: true });
    writeFileSync(join(dir, '.claude', 'worktrees', 'agent-1', 'copy.md'), '');
    writeFileSync(join(dir, '.claude', 'settings.md'), '');
  });
  after(() => rmSync(dir, { recursive: true, force: true }));

  test('returns files recursively as root-relative POSIX paths, sorted', () => {
    assert.deepEqual(walk(dir, { skip: ['node_modules'] }), ['.claude/settings.md', 'a/b/x.md', 'top.md']);
  });
  test('skips named directories', () => {
    assert.ok(!walk(dir, { skip: ['node_modules'] }).some((p) => p.includes('node_modules')));
  });
  // Agent worktrees are full repo copies (gitignored): checking them reports other branches' work.
  test('always skips .claude/worktrees', () => {
    assert.ok(!walk(dir).some((p) => p.includes('worktrees')));
  });
});

describe('classification works on POSIX-normalised relative paths', () => {
  test('reference excludes SKILL, README and underscore files', () => {
    assert.ok(isReference('claude/plugins/p/skills/s/references/a.md'));
    assert.ok(!isReference('claude/plugins/p/skills/s/SKILL.md'));
    assert.ok(!isReference('claude/plugins/p/README.md'));
    assert.ok(!isReference('claude/plugins/p/_shared/a.md'));
    assert.ok(!isReference('claude/plugins/p/skills/s/_draft.md'));
  });
  test('ADR needs a four-digit prefix and is not the template', () => {
    assert.ok(isAdr('docs/adr/0014-docs.md'));
    assert.ok(!isAdr('docs/adr/0000-template.md'));
    assert.ok(!isAdr('docs/adr/README.md'));
  });
  test('size-limited folders are references, checklists and versions', () => {
    assert.ok(isSizeLimitedReference('a/references/b.md'));
    assert.ok(isSizeLimitedReference('a/checklists/b.md'));
    assert.ok(isSizeLimitedReference('a/versions/b.md'));
    assert.ok(!isSizeLimitedReference('a/other/b.md'));
  });
});
