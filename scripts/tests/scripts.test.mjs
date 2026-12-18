import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { cpSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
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
  test('sync-version --set refuses a version the release workflow cannot make and writes nothing', () => {
    const before = readFileSync(join(scripts, '..', 'version.json'), 'utf8');
    assert.throws(() => run('sync-version.mjs', '--set', '1.2'), (e) => /not a release/.test(e.stderr) && e.status === 1);
    assert.equal(readFileSync(join(scripts, '..', 'version.json'), 'utf8'), before);
  });
  test('release without a command prints the usage and fails', () =>
    assert.throws(() => run('release.mjs'), (e) => /Usage/.test(e.stderr) && e.status === 1));
  test('release notes prints one version of a changelog file', () => {
    const dir = mkdtempSync(join(tmpdir(), 'notes-'));
    try {
      writeFileSync(join(dir, 'CHANGELOG.md'), '# Changelog\n\n## 1.0.1 · 2026-12-20\n\n### Fixes\n- A\n\n## 1.0.0 · 2026-12-13\n');
      assert.equal(run('release.mjs', 'notes', '1.0.1', join(dir, 'CHANGELOG.md')), '### Fixes\n- A\n');
    } finally { rmSync(dir, { recursive: true, force: true }); }
  });
  test('build-llms-txt --check does not crash on a path error', () => {
    try { run('build-llms-txt.mjs', '--check'); } catch (e) { assert.ok(!/ENOENT|Cannot find/.test(e.stderr), e.stderr); }
  });
  test('new-package without a name prints the usage and fails', () => {
    assert.throws(() => run('new-package.mjs'), (e) => /Usage/.test(e.stderr) && e.status === 1);
  });
  test('new-package refuses a package without a level and writes nothing', () => {
    const repo = mkdtempSync(join(tmpdir(), 'new-package-'));
    try {
      const create = () => execFileSync(process.execPath, [join(scripts, 'new-package.mjs'), 'Unknown'], { encoding: 'utf8', stdio: 'pipe', env: { ...process.env, MODERATO_REPO_ROOT: repo } });
      assert.throws(create, (e) => /no package level/.test(e.stderr) && e.status === 1);
    } finally { rmSync(repo, { recursive: true, force: true }); }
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
      const written = create();
      assert.match(written, /Written:/);
      for (const file of ['PublicAPI.Shipped.txt', 'PublicAPI.Unshipped.txt'])
        assert.equal(readFileSync(join(repo, 'src/dotnet/Moderato.Results', file), 'utf8'), '#nullable enable\n', file);
      assert.match(create(), /Moderato\.Results: nothing to do/);
    } finally { rmSync(repo, { recursive: true, force: true }); }
  });
  test('committed llms.txt contains only POSIX link targets', () => {
    const txt = readFileSync(join(scripts, '..', 'llms.txt'), 'utf8');
    assert.ok(!/\]\([^)]*\\/.test(txt));
  });
});

describe('snippets', () => {
  const setUp = () => {
    const repo = mkdtempSync(join(tmpdir(), 'snippets-'));
    const write = (file, text) => { mkdirSync(join(repo, file, '..'), { recursive: true }); writeFileSync(join(repo, file), text); };
    write('tests/Banking/src/Banking.Domain/Banking.Domain.csproj', '<Project />');
    write('tests/Banking/src/Banking.Domain/Account.cs', 'namespace B;\n// <snippet:account>\npublic class Account;\n// </snippet:account>\n');
    write('claude/skill.md', '# Skill\n<!-- snippet: account -->\n```csharp\nold\n```\n');
    const snippets = (...args) => execFileSync(process.execPath, [join(scripts, 'snippets.mjs'), ...args], { encoding: 'utf8', stdio: 'pipe', env: { ...process.env, MODERATO_REPO_ROOT: repo } });
    return { repo, write, snippets };
  };

  test('--check fails naming the doc whose block drifted from the region', () => {
    const { repo, snippets } = setUp();
    try { assert.throws(() => snippets('--check'), (e) => e.status === 1 && /claude\/skill\.md/.test(e.stderr)); }
    finally { rmSync(repo, { recursive: true, force: true }); }
  });
  test('writes the region into the doc, after which --check passes', () => {
    const { repo, snippets } = setUp();
    try {
      snippets();
      assert.equal(readFileSync(join(repo, 'claude/skill.md'), 'utf8'), '# Skill\n<!-- snippet: account -->\n```csharp\n// Banking.Domain/Account.cs\npublic class Account;\n```\n');
      assert.match(snippets('--check'), /up to date/);
    } finally { rmSync(repo, { recursive: true, force: true }); }
  });
  test('--check fails on a snippet no region defines and on a region no doc uses', () => {
    const { repo, write, snippets } = setUp();
    try {
      write('claude/skill.md', '<!-- snippet: missing -->\n```csharp\n```\n');
      assert.throws(() => snippets('--check'), (e) => /missing/.test(e.stderr) && /account is used by no doc/.test(e.stderr));
    } finally { rmSync(repo, { recursive: true, force: true }); }
  });
});
