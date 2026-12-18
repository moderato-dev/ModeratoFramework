#!/usr/bin/env node
// Release workflow steps (ADR-0038, #106); the logic lives in lib/release.mjs.
// Usage:
//   node scripts/release.mjs plan                      prints key=value lines for $GITHUB_OUTPUT
//     dispatched (GITHUB_REF_NAME=<branch>, CHANNEL=release|preview): computes the next version from the commits.
//     Needs the full history with tags and GH_TOKEN (gh release list).
//   node scripts/release.mjs range <tag>               prints the git range of that release's notes (previous release base..tag; empty for the first release)
//   node scripts/release.mjs notes <version> <changelog>   prints that version's section of a git-cliff changelog
import { execFileSync, spawnSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import {
  parseVersion, nextVersion, releaseFromTag, floatingAliases, npmPublishTag, sliceChangelog, releaseRefProblem, lastReleaseTag, reachableReleases, releaseRange,
} from './lib/release.mjs';

const run = (cmd, ...args) => execFileSync(cmd, args, { encoding: 'utf8' });
const lines = (text) => text.split('\n').map((l) => l.trim()).filter(Boolean);
const fail = (message) => {
  console.error(`::error::${message}`);
  process.exit(1);
};

const isAncestorOf = (head) => (ref) => spawnSync('git', ['merge-base', '--is-ancestor', ref, head], { stdio: 'ignore' }).status === 0;

function plan() {
  const ref = process.env.GITHUB_REF_NAME ?? '';
  const allTags = lines(run('git', 'tag', '--list', 'v*'));
  const released = lines(run('gh', 'release', 'list', '--limit', '1000', '--json', 'tagName', '--jq', '.[].tagName'));
  const channel = process.env.CHANNEL === 'preview' ? 'preview' : 'release';
  const problem = releaseRefProblem([ref], channel);
  if (problem) fail(problem);
  // A stamped tag is a detached child commit, never an ancestor of HEAD (`--merged` would miss it): each tag counts through its parent.
  const reachable = reachableReleases(allTags, isAncestorOf('HEAD'));
  const merged = reachable.map((r) => r.tag);
  const since = lastReleaseTag(merged);
  const messages = run('git', 'log', '--format=%B%x1e', ...(since ? [`${reachable.find((r) => r.tag === since).base}..HEAD`] : ['HEAD'])).split('\x1e').map((m) => m.trim()).filter(Boolean);
  const version = nextVersion({ tags: merged, messages, channel, branch: ref });
  // A tag without a release (an earlier run that failed) also blocks: versions are never reused.
  const release = releaseFromTag(`v${version}`, { released: [...released, ...allTags] });
  const aliases = floatingAliases(release.version, allTags);
  const output = {
    version: release.version,
    tag: release.tag,
    prerelease: release.prerelease,
    latest: aliases.npm.includes('latest'),
    'npm-tag': npmPublishTag(release.version, aliases.npm),
    'npm-aliases': aliases.npm.slice(1).join(' '),
    'image-tags': aliases.image.join(' '),
  };
  for (const [key, value] of Object.entries(output)) console.log(`${key}=${value}`);
  console.error(JSON.stringify(output, null, 2));
}

const [command, ...args] = process.argv.slice(2);
try {
  if (command === 'plan') plan();
  else if (command === 'range' && args.length === 1) console.log(releaseRange(args[0], lines(run('git', 'tag', '--list', 'v*')), isAncestorOf(args[0])));
  else if (command === 'notes' && args.length === 2) process.stdout.write(sliceChangelog(readFileSync(args[1], 'utf8'), args[0]));
  else fail('Usage: node scripts/release.mjs plan | range <tag> | notes <version> <changelog>');
} catch (e) {
  fail(e.message);
}
