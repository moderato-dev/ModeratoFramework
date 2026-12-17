#!/usr/bin/env node
// Skill evals (claude/EVALS.md): each eval in claude/evals.json runs headless in a fresh copy of samples/Ticketing;
// records tokens, cost, duration and a deterministic verdict. Uses the caller's Claude Code login (CI: CLAUDE_CODE_OAUTH_TOKEN).
// Usage: node scripts/evals.mjs [--only id,id] [--compare] [--max N] [--max-turns N] [--model M] [--out dir] [--dry-run]
import { readFileSync, writeFileSync, mkdirSync, mkdtempSync, cpSync, readdirSync, existsSync, appendFileSync, rmSync, symlinkSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, dirname } from 'node:path';
import { execFileSync, spawnSync } from 'node:child_process';
import { parseArgs } from 'node:util';
import { repoRoot } from './lib/paths.mjs';
import { parseRun, judge, selectRuns, validateEvals, renderSummary, claudeArgs, sampleCopy } from './lib/evals.mjs';

const root = repoRoot(import.meta.url);
const { values: opt } = parseArgs({
  options: {
    only: { type: 'string', default: '' },
    compare: { type: 'boolean', default: false },
    max: { type: 'string', default: '12' },
    'max-turns': { type: 'string', default: '80' },
    model: { type: 'string', default: '' },
    out: { type: 'string', default: join(root, 'artifacts/evals') },
    'dry-run': { type: 'boolean', default: false },
  },
});

const fail = (message) => {
  console.error(message);
  process.exit(1);
};

const evals = JSON.parse(readFileSync(join(root, 'claude/evals.json'), 'utf8'));
const errors = validateEvals(evals);
if (errors.length) fail(`claude/evals.json:\n${errors.join('\n')}`);
let runs;
try { runs = selectRuns(evals, { only: opt.only, compare: opt.compare, max: Number(opt.max) }); } catch (e) { fail(e.message); }
if (opt['dry-run']) {
  console.log(runs.map((r) => `${r.eval.id} (${r.variant})`).join('\n'));
  process.exit(0);
}

const git = (cwd, ...args) => execFileSync('git', ['-c', 'user.name=evals', '-c', 'user.email=evals@localhost', ...args], { cwd, encoding: 'utf8', maxBuffer: 64 << 20 });
const plugins = readdirSync(join(root, 'claude/plugins')).map((d) => join(root, 'claude/plugins', d)).filter((d) => existsSync(join(d, '.claude-plugin/plugin.json')));

// A standalone copy of the sample (tracked files only, own git repo): the framework's CLAUDE.md stays out of the context.
// The local feeds (node scripts/pack-local.mjs, pack-local-js.mjs) are linked in so the sample can restore and build.
const scratch = mkdtempSync(join(tmpdir(), 'moderato-evals-'));
const { work, links } = sampleCopy(scratch, root);
for (const { target, path } of links) {
  if (existsSync(target)) symlinkSync(target, path, 'junction');
  else console.warn(`No ${target}: the sample cannot restore Moderato packages (run node scripts/pack-local.mjs / pack-local-js.mjs).`);
}
for (const file of git(root, 'ls-files', '-z', 'samples/Ticketing').split('\0').filter(Boolean)) {
  const target = join(work, file.slice('samples/Ticketing/'.length));
  mkdirSync(dirname(target), { recursive: true });
  cpSync(join(root, file), target);
}
git(work, 'init', '-q');
git(work, 'add', '-A');
git(work, 'commit', '-qm', 'baseline');

mkdirSync(opt.out, { recursive: true });
const report = {
  startedAt: new Date().toISOString(),
  claudeVersion: execFileSync('claude', ['--version'], { encoding: 'utf8' }).trim(),
  commit: git(root, 'rev-parse', '--short', 'HEAD').trim(),
  model: opt.model || 'default',
  runs: [],
};

for (const { eval: e, variant } of runs) {
  const name = `${e.id}.${variant}`;
  console.log(`> ${name}: ${e.prompt}`);
  const args = claudeArgs(e, { variant, plugins, maxTurns: opt['max-turns'], model: opt.model });
  const proc = spawnSync('claude', args, { cwd: work, encoding: 'utf8', timeout: 45 * 60_000, maxBuffer: 64 << 20 });
  git(work, 'add', '-A');
  const diff = git(work, 'diff', '--cached', '--no-color');
  git(work, 'reset', '-q', '--hard');
  git(work, 'clean', '-fdxq');
  writeFileSync(join(opt.out, `${name}.json`), proc.stdout ?? '');
  writeFileSync(join(opt.out, `${name}.diff`), diff);
  const usage = parseRun(proc.stdout ?? '');
  const verdict = judge(e, { diff, result: usage.result, status: usage.status, isError: usage.isError });
  const { result, ...measured } = usage;
  report.runs.push({ id: e.id, skill: e.skill, variant, ...verdict, ...measured });
  console.log(`  ${verdict.pass ? 'pass' : 'fail'}, ${usage.tokens.total} tokens, ${usage.status}${proc.error ? `, ${proc.error.message}` : ''}`);
}
rmSync(scratch, { recursive: true, force: true });

const summary = renderSummary(report);
writeFileSync(join(opt.out, 'evals-report.json'), JSON.stringify(report, null, 2) + '\n');
writeFileSync(join(opt.out, 'summary.md'), summary);
if (process.env.GITHUB_STEP_SUMMARY) appendFileSync(process.env.GITHUB_STEP_SUMMARY, summary);
console.log(`\n${summary}\nWritten: ${join(opt.out, 'evals-report.json')}`);
// Failing evals are data, not a broken run; no output at all (login, CLI) is.
if (report.runs.every((r) => r.status === 'no-output')) fail('No run produced output: check the Claude Code login.');
