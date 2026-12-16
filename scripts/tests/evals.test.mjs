import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { execFileSync } from 'node:child_process';
import { join, dirname } from 'node:path';
import { fileURLToPath } from 'node:url';
import { parseRun, addedLines, judge, selectRuns, validateEvals, renderSummary, HARD_MAX_RUNS } from '../lib/evals.mjs';

const here = dirname(fileURLToPath(import.meta.url));
const recorded = readFileSync(join(here, 'fixtures/claude-result.json'), 'utf8');

describe('parseRun reads the usage of a headless Claude Code run', () => {
  test('a recorded --output-format json result gives tokens, cost, duration and turns', () => {
    const run = parseRun(recorded);
    assert.equal(run.status, 'success');
    assert.equal(run.isError, false);
    assert.deepEqual(run.tokens, { input: 2, output: 4, cacheCreation: 14858, cacheRead: 12450, total: 27314 });
    assert.equal(run.costUsd, 0.121442);
    assert.equal(run.durationMs, 1550);
    assert.equal(run.turns, 1);
    assert.deepEqual(run.models, ['claude-opus-5-5']);
    assert.equal(run.result, 'OK');
  });
  test('tokens are summed over every model the run used (subagents included)', () => {
    const run = parseRun(JSON.stringify({
      type: 'result', subtype: 'success', is_error: false, usage: { input_tokens: 1, output_tokens: 1 },
      modelUsage: {
        a: { inputTokens: 10, outputTokens: 20, cacheReadInputTokens: 30, cacheCreationInputTokens: 40, costUSD: 1 },
        b: { inputTokens: 1, outputTokens: 2, cacheReadInputTokens: 3, cacheCreationInputTokens: 4, costUSD: 0.5 },
      },
    }));
    assert.deepEqual(run.tokens, { input: 11, output: 22, cacheCreation: 44, cacheRead: 33, total: 110 });
    assert.deepEqual(run.models, ['a', 'b']);
  });
  test('without modelUsage the result usage is used', () => {
    const run = parseRun(JSON.stringify({ type: 'result', subtype: 'success', usage: { input_tokens: 5, output_tokens: 6, cache_read_input_tokens: 7, cache_creation_input_tokens: 8 } }));
    assert.deepEqual(run.tokens, { input: 5, output: 6, cacheCreation: 8, cacheRead: 7, total: 26 });
  });
  test('a verbose run (array of messages) is read from its result message', () => {
    const run = parseRun(JSON.stringify([{ type: 'system' }, JSON.parse(recorded)]));
    assert.equal(run.tokens.total, 27314);
  });
  test('a run that hit the turn limit is an error but keeps its usage', () => {
    const run = parseRun(JSON.stringify({ type: 'result', subtype: 'error_max_turns', is_error: true, usage: { input_tokens: 3, output_tokens: 4 } }));
    assert.equal(run.status, 'error_max_turns');
    assert.equal(run.isError, true);
    assert.equal(run.tokens.total, 7);
  });
  test('no or broken output is reported as no-output with zero tokens', () => {
    for (const text of ['', 'not json', '{"type":"system"}']) {
      const run = parseRun(text);
      assert.equal(run.status, 'no-output');
      assert.equal(run.isError, true);
      assert.equal(run.tokens.total, 0);
    }
  });
});

describe('addedLines keeps what a run added to the sample', () => {
  test('keeps added lines and the new file paths, drops removed and context lines', () => {
    const diff = ['diff --git a/x.cs b/x.cs', '--- a/x.cs', '+++ b/x.cs', '@@ -1 +1 @@', ' context', '-removed IQueryable', '+added Result'].join('\n');
    assert.equal(addedLines(diff), '+++ b/x.cs\n+added Result');
  });
});

describe('judge applies the deterministic checks of an eval', () => {
  const evalDef = {
    id: 'x',
    checks: [
      { in: 'added', match: 'RequireAuthorization', why: 'endpoint requires authorization' },
      { in: 'added', match: 'IQueryable', absent: true, why: 'no IQueryable' },
      { in: 'result', match: 'verdict', flags: 'i', why: 'gives a verdict' },
    ],
  };
  test('passes when every check holds', () => {
    assert.deepEqual(judge(evalDef, { diff: '+++ b/a.cs\n+.RequireAuthorization()', result: 'Verdict: ok' }), { pass: true, failed: [] });
  });
  test('fails with the reason of each check that does not hold', () => {
    const verdict = judge(evalDef, { diff: '+IQueryable<T> q', result: '' });
    assert.equal(verdict.pass, false);
    assert.deepEqual(verdict.failed, ['endpoint requires authorization', 'no IQueryable', 'gives a verdict']);
  });
  test('a removed line does not count as added', () => {
    assert.equal(judge(evalDef, { diff: '-IQueryable\n+RequireAuthorization', result: 'verdict' }).pass, true);
  });
});

describe('selectRuns picks the evals of one workflow run within the cap', () => {
  const evals = [{ id: 'a' }, { id: 'b' }, { id: 'c' }];
  test('all evals with the plugins by default', () => {
    assert.deepEqual(selectRuns(evals, { max: 10 }).map((r) => `${r.eval.id}:${r.variant}`), ['a:plugins', 'b:plugins', 'c:plugins']);
  });
  test('only the named evals, in file order', () => {
    assert.deepEqual(selectRuns(evals, { only: 'c, a', max: 10 }).map((r) => r.eval.id), ['a', 'c']);
  });
  test('compare runs each eval with and without the plugins', () => {
    assert.deepEqual(selectRuns(evals, { only: 'b', compare: true, max: 10 }).map((r) => r.variant), ['plugins', 'none']);
  });
  test('an unknown eval id is refused', () => assert.throws(() => selectRuns(evals, { only: 'zz', max: 10 }), /unknown eval: zz/));
  test('more runs than the cap are refused, not trimmed', () => assert.throws(() => selectRuns(evals, { max: 2 }), /3 runs exceed the cap of 2/));
  test('the cap itself cannot be raised above the hard maximum', () =>
    assert.throws(() => selectRuns(evals, { max: HARD_MAX_RUNS + 1 }), /hard maximum/));
});

describe('validateEvals guards the eval list', () => {
  const ok = { id: 'a', skill: 's', prompt: 'p', expect: 'e', checks: [{ in: 'added', match: 'x', why: 'w' }] };
  test('a complete eval has no errors', () => assert.deepEqual(validateEvals([ok]), []));
  test('duplicate ids, missing fields, bad regexes and unknown subjects are errors', () => {
    const errors = validateEvals([ok, { ...ok, prompt: '' }, { ...ok, id: 'b', checks: [{ in: 'diff', match: '(', why: '' }] }, { ...ok, id: 'c', checks: [] }]);
    assert.ok(errors.some((e) => /duplicate id a/.test(e)), errors.join('\n'));
    assert.ok(errors.some((e) => /a: prompt missing/.test(e)), errors.join('\n'));
    assert.ok(errors.some((e) => /b: check 1 in must be added or result/.test(e)), errors.join('\n'));
    assert.ok(errors.some((e) => /b: check 1 has an invalid regex/.test(e)), errors.join('\n'));
    assert.ok(errors.some((e) => /b: check 1 why missing/.test(e)), errors.join('\n'));
    assert.ok(errors.some((e) => /c: no checks/.test(e)), errors.join('\n'));
  });
  test('the committed eval list is valid', () => {
    const evals = JSON.parse(readFileSync(join(here, '../../claude/evals.json'), 'utf8'));
    assert.deepEqual(validateEvals(evals), []);
    assert.ok(evals.length <= HARD_MAX_RUNS, 'a full run must fit the hard maximum');
  });
});

describe('renderSummary writes the job summary', () => {
  const report = {
    startedAt: '2026-12-20T03:00:00Z', claudeVersion: '2.1.348', commit: 'abc1234',
    runs: [
      { id: 'a', skill: 's', variant: 'plugins', pass: true, failed: [], status: 'success', durationMs: 61000, turns: 3, costUsd: 0.5, tokens: { input: 1, output: 2, cacheCreation: 3, cacheRead: 4, total: 10 } },
      { id: 'b', skill: 's', variant: 'none', pass: false, failed: ['no IQueryable'], status: 'error_max_turns', durationMs: 1000, turns: 40, costUsd: null, tokens: { input: 0, output: 0, cacheCreation: 0, cacheRead: 0, total: 0 } },
    ],
  };
  const md = renderSummary(report);
  test('one row per run with tokens, cost, duration and the verdict', () => {
    assert.match(md, /\| a \| s \| plugins \| pass \| 10 \| 1 \| 2 \| 3 \| 4 \| 0\.50 \| 61s \| 3 \|/);
    assert.match(md, /\| b \| s \| none \| fail: no IQueryable \(error_max_turns\) \| 0 \| 0 \| 0 \| 0 \| 0 \| - \| 1s \| 40 \|/);
  });
  test('a totals line and the versions measured', () => {
    assert.match(md, /1\/2 passed, 10 tokens, \$0\.50/);
    assert.match(md, /Claude Code 2\.1\.348, commit abc1234/);
  });
});

describe('evals.mjs entry point (dry run: never calls Claude)', () => {
  const run = (...args) => execFileSync(process.execPath, [join(here, '../evals.mjs'), '--dry-run', ...args], { encoding: 'utf8', stdio: 'pipe' });
  test('lists the runs it would make', () => assert.match(run('--only', 'review', '--compare'), /review \(plugins\)\nreview \(none\)/));
  test('refuses a selection above the cap', () =>
    assert.throws(() => run('--max', '1'), (e) => /runs exceed the cap of 1/.test(e.stderr) && e.status === 1));
});
