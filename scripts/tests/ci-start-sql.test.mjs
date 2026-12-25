// scripts/ci/start-sql.sh with a fake `docker`: each container is "ready" or "crash".
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { chmodSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import { repoRoot } from '../lib/paths.mjs';

const root = join(repoRoot(import.meta.url), '..');

function start(...containers) {
  const dir = mkdtempSync(join(tmpdir(), 'start-sql-'));
  try {
    writeFileSync(join(dir, 'runs'), '');
    writeFileSync(join(dir, 'env'), '');
    writeFileSync(join(dir, 'docker'), `#!/usr/bin/env bash
states=(${containers.join(' ')})
state="\${states[$(($(wc -l < "${dir}/runs") - 1))]}"
case "$1" in
  run) echo run >> "${dir}/runs" ;;
  logs) [ "$state" = ready ] && echo 'SQL Server is now ready for client connections' || echo 'core dump' ;;
  inspect) [ "$state" = ready ] && echo true || echo false ;;
esac
`);
    chmodSync(join(dir, 'docker'), 0o755);
    const { status, stderr } = spawnSync('bash', [join(root, 'scripts/ci/start-sql.sh')], {
      encoding: 'utf8',
      env: { ...process.env, PATH: `${dir}:${process.env.PATH}`, GITHUB_ENV: join(dir, 'env'), MODERATO_SQL_POLL_SECONDS: '0' },
    });
    return { status, stderr, runs: readFileSync(join(dir, 'runs'), 'utf8').trim().split('\n').length, env: readFileSync(join(dir, 'env'), 'utf8') };
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
}

test('SQL Server that starts is started once', () => {
  const { status, runs, env } = start('ready');
  assert.equal(status, 0);
  assert.equal(runs, 1);
  assert.match(env, /^MODERATO_TEST_SQL=/);
});

test('SQL Server that crashes at start is started once more', () => {
  const { status, runs, env } = start('crash', 'ready');
  assert.equal(status, 0);
  assert.equal(runs, 2);
  assert.match(env, /^MODERATO_TEST_SQL=/);
});

test('SQL Server that crashes twice fails the step with its log', () => {
  const { status, runs, stderr, env } = start('crash', 'crash');
  assert.equal(status, 1);
  assert.equal(runs, 2);
  assert.match(stderr, /core dump/);
  assert.equal(env, '');
});
