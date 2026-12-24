import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { chmodSync, cpSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { normalizeEol } from '../lib/frontmatter.mjs';
import { repoRoot } from '../lib/paths.mjs';
import { writeLlmsRepo } from './fixtures/llms-repo.mjs';

// #411: the steps of release.yml that handle llms.txt run here as written, against a temporary repository.
const root = join(repoRoot(import.meta.url), '..');
const workflow = normalizeEol(readFileSync(join(root, '.github/workflows/release.yml'), 'utf8'));

/** The script of the workflow step whose name starts with `name`. */
function stepScript(name) {
  const step = workflow.split(/\n(?= {6}- )/).find((s) => s.startsWith(`      - name: ${name}`));
  assert.ok(step, `release.yml has no step "${name}"`);
  const [, block] = step.match(/\n {8}run: \|\n((?: {10}.*\n?|\n)+)/) ?? [];
  return block ? block.replace(/^ {10}/gm, '') : step.match(/\n {8}run: (.+)/)[1];
}

const bash = (script, cwd, env = {}) =>
  execFileSync('bash', ['-eo', 'pipefail', '-c', script], { cwd, encoding: 'utf8', stdio: 'pipe', env: { ...process.env, ...env } });

function inTemporaryFolder(run) {
  const folder = mkdtempSync(join(tmpdir(), 'release-'));
  try { run(folder); }
  finally { rmSync(folder, { recursive: true, force: true }); }
}

/** A clone of a small repository with the real generator and .gitignore, and a version stamp that only writes version.json. */
function setUpRepository(folder) {
  const repo = join(folder, 'repo');
  const git = (...args) => execFileSync('git', args, { cwd: repo, encoding: 'utf8', stdio: 'pipe' }).trim();
  mkdirSync(repo);
  writeLlmsRepo(repo, {
    'scripts/sync-version.mjs': "import { writeFileSync } from 'node:fs';\nwriteFileSync('version.json', JSON.stringify({ version: process.argv[3] }));\n",
  });
  for (const file of ['.gitignore', 'scripts/build-llms-txt.mjs', 'scripts/lib'])
    cpSync(join(root, file), join(repo, file), { recursive: true });
  execFileSync('git', ['init', '--quiet', '--bare', join(folder, 'origin.git')]);
  git('init', '--quiet', '--initial-branch=main');
  git('remote', 'add', 'origin', join(folder, 'origin.git'));
  git('add', '--all');
  git('-c', 'user.name=t', '-c', 'user.email=t@example.com', 'commit', '--quiet', '--message', 'start');
  git('push', '--quiet', 'origin', 'main');
  return { repo, git };
}

describe('the release makes llms.txt', () => {
  test('the stamped tag commit contains it with the released version; no branch changes', () => inTemporaryFolder((folder) => {
    const { repo, git } = setUpRepository(folder);
    const main = git('rev-parse', 'main');

    bash(stepScript('Commit the stamped tree'), repo, { VERSION: '1.2.3', TAG: 'v1.2.3' });

    assert.match(git('show', 'v1.2.3:llms.txt'), /Version 1\.2\.3/);
    assert.match(git('show', 'v1.2.3:version.json'), /1\.2\.3/);
    const pushed = git('ls-remote', 'origin').split('\n').map((line) => line.split('\t'));
    assert.ok(pushed.some(([, ref]) => ref === 'refs/tags/v1.2.3'));
    assert.deepEqual(pushed.filter(([, ref]) => ref.startsWith('refs/heads/')), [[main, 'refs/heads/main']]);
  }));

  test('the packed release files contain it', () => inTemporaryFolder((folder) => {
    writeFileSync(join(folder, 'llms.txt'), '# Moderato\n');
    bash(stepScript('AI index'), folder);
    assert.equal(readFileSync(join(folder, 'release/llms.txt'), 'utf8'), '# Moderato\n');
  }));

  test('the GitHub release gets it as an attachment', () => inTemporaryFolder((folder) => {
    const gh = join(folder, 'gh');
    writeFileSync(gh, '#!/bin/sh\nprintf "%s\\n" "$@" > gh-arguments.txt\n');
    chmodSync(gh, 0o755);

    bash(stepScript('Create the release'), folder, {
      PATH: `${folder}:${process.env.PATH}`, TAG: 'v1.2.3', PRERELEASE: 'true', LATEST: 'false', GITHUB_REPOSITORY: 'o/r',
    });

    assert.deepEqual(readFileSync(join(folder, 'gh-arguments.txt'), 'utf8').split('\n').slice(0, 4), ['release', 'create', 'v1.2.3', 'release/llms.txt']);
  }));
});
