#!/usr/bin/env node
// CI change detection (#133): prints `<job>=true|false` per job of ci.yml for $GITHUB_OUTPUT.
// Pull request: the files of the merge commit against its first parent (the base branch; checkout with fetch-depth 2);
// --no-renames: a moved file counts at its old and its new path.
// Anything else (workflow_dispatch), or when git cannot tell: every job.
import { execFileSync } from 'node:child_process';
import { affectedJobs, ALL_JOBS } from '../lib/ci-changes.mjs';

let jobs = Object.fromEntries(ALL_JOBS.map((job) => [job, true]));
if (process.env.GITHUB_EVENT_NAME === 'pull_request') {
  try {
    const files = execFileSync('git', ['diff', '--name-only', '--no-renames', 'HEAD^1', 'HEAD'], { encoding: 'utf8' }).split('\n').filter(Boolean);
    console.error(`Changed files (${files.length}):\n${files.join('\n')}`);
    jobs = affectedJobs(files);
  } catch (e) {
    console.error(`No diff (${e.message.split('\n')[0]}): every job runs.`);
  }
}
for (const [job, run] of Object.entries(jobs)) console.log(`${job}=${run}`);
