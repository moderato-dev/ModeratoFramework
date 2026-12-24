import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync, spawnSync } from 'node:child_process';
import { existsSync, mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { repoRoot } from '../lib/paths.mjs';
import { writeLlmsRepo } from './fixtures/llms-repo.mjs';

// #411 / ADR-0014: the AI index is made at a release; the repository keeps only its generator.
const root = join(repoRoot(import.meta.url), '..');

/** Runs the generator on a temporary repository. */
function generate({ changes, args = [] }) {
  const repo = mkdtempSync(join(tmpdir(), 'llms-'));
  try {
    writeLlmsRepo(repo, changes);
    const { status, stderr } = spawnSync(process.execPath, [join(root, 'scripts/build-llms-txt.mjs'), ...args], { encoding: 'utf8', env: { ...process.env, MODERATO_REPO_ROOT: repo } });
    const target = join(repo, 'llms.txt');
    return { status, stderr, text: existsSync(target) ? readFileSync(target, 'utf8') : undefined };
  } finally { rmSync(repo, { recursive: true, force: true }); }
}

describe('llms.txt is not kept in git', () => {
  test('git does not track it', () =>
    assert.equal(execFileSync('git', ['ls-files', 'llms.txt'], { cwd: root, encoding: 'utf8' }), ''));
  test('git ignores a locally generated one', () =>
    assert.equal(spawnSync('git', ['check-ignore', '--quiet', '--no-index', 'llms.txt'], { cwd: root }).status, 0));
});

describe('build-llms-txt writes the index', () => {
  test('with the version, the skills, the references and the ADRs', () => {
    const { status, text } = generate({});
    assert.equal(status, 0);
    assert.match(text, /Version 0\.0\.0-dev/);
    assert.match(text, /- \[p\/s\]\(claude\/plugins\/p\/skills\/s\/SKILL\.md\): Use for s\./);
    assert.match(text, /- \[Reference R\]\(claude\/plugins\/p\/skills\/s\/references\/r\.md\)/);
    assert.match(text, /- \[ADR-0001: First\]\(docs\/adr\/0001-first\.md\)/);
  });
  test('with one line per UI component, whose page is no reference of its own', () => {
    const { text } = generate({});
    assert.match(text, /## Components\n- \[Chip\]\(claude\/plugins\/p\/skills\/s\/references\/components\/Chip\.md\): A short label\.\n/);
    assert.equal(text.match(/Chip\.md/g).length, 1);
  });
  test('never with a broken link', () => {
    const { status, text } = generate({ changes: { 'CHANGELOG.md': null } });
    assert.equal(status, 1);
    assert.equal(text, undefined);
  });
});

describe('build-llms-txt --check proves the generator without a committed file', () => {
  const check = (changes) => generate({ changes, args: ['--check'] });

  test('passes and writes nothing', () => {
    const { status, stderr, text } = check();
    assert.equal(status, 0, stderr);
    assert.equal(text, undefined);
  });
  test('passes on this repository', () =>
    execFileSync(process.execPath, [join(root, 'scripts/build-llms-txt.mjs'), '--check'], { stdio: 'pipe' }));
  test('fails naming a link to a file that does not exist', () => {
    const { status, stderr } = check({ 'claude/EVALS.md': null });
    assert.equal(status, 1);
    assert.match(stderr, /broken link claude\/EVALS\.md/);
  });
  test('fails naming a skill without a description', () => {
    const { status, stderr } = check({ 'claude/plugins/p/skills/s/SKILL.md': '---\nname: s\n---\n# S\n' });
    assert.equal(status, 1);
    assert.match(stderr, /claude\/plugins\/p\/skills\/s\/SKILL\.md: no name or description/);
  });
  test('fails naming a section that lists nothing', () => {
    const { status, stderr } = check({ 'claude/plugins/p/skills/s/references/r.md': null, 'claude/plugins/p/skills/s/references/components.md': null });
    assert.equal(status, 1);
    assert.match(stderr, /section References is empty/);
  });
});
