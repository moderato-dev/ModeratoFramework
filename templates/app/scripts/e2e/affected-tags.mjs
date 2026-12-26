#!/usr/bin/env node
// The E2E-fast tags a change touches (frontend-testing skill): changed paths → Playwright tags, from src/web/e2e/areas.json.
//   node scripts/e2e/affected-tags.mjs [--base <ref>] [--areas <file>]   prints "@catalog|@booking" (a --grep), or nothing
// Changed = every difference with the base (default: where HEAD left origin's default branch; E2E_BASE overrides) plus untracked
// files, relative to the app folder (run it there). areas.json: { "all": [paths every flow depends on], "areas": { "@tag": [paths] } };
// a path ending in "/" is a folder, anything else one file. Paths no entry covers (docs, unit tests) select nothing.
import { execFileSync } from 'node:child_process';
import { existsSync, readFileSync } from 'node:fs';
import { pathToFileURL } from 'node:url';

// A module's tests lie in its folder (src/<Module>/<Module>.Domain.Tests/): no flow runs them.
const moduleTest = /^src\/[^/]+\/[^/]+Tests\//;

/** The tags of the areas the changed paths touch, in the order of areas.json. */
export function selectTags(changedPaths, { all = [], areas = {} }) {
  const tags = Object.keys(areas);
  const wrong = tags.filter((tag) => !/^@[\w-]+$/.test(tag));
  if (wrong.length > 0) throw new Error(`Area tags start with @ (Playwright tags): ${wrong.join(', ')}`);
  const paths = changedPaths.map((path) => path.replaceAll('\\', '/')).filter((path) => !moduleTest.test(path));
  const covers = (entries) => paths.some((path) => entries.some((entry) => (entry.endsWith('/') ? path.startsWith(entry) : path === entry)));
  if (covers(all)) return tags;
  return tags.filter((tag) => covers(areas[tag]));
}

function git(...args) {
  return execFileSync('git', args, { encoding: 'utf8', stdio: ['ignore', 'pipe', 'ignore'] });
}

function base() {
  if (process.env.E2E_BASE) return process.env.E2E_BASE;
  try {
    return git('merge-base', 'HEAD', 'origin/HEAD').trim();
  } catch {
    return 'HEAD';
  }
}

function changedPaths(ref) {
  const lines = (text) => text.split('\n').filter(Boolean);
  return [...lines(git('diff', '--name-only', '--relative', ref)), ...lines(git('ls-files', '--others', '--exclude-standard'))];
}

if (import.meta.url === pathToFileURL(process.argv[1] ?? '').href) {
  const option = (name) => (process.argv.includes(name) ? process.argv[process.argv.indexOf(name) + 1] : undefined);
  const areasFile = option('--areas') ?? 'src/web/e2e/areas.json';
  if (!existsSync(areasFile)) {
    console.error(`No ${areasFile}: no end-to-end areas yet.`);
    process.exit(0);
  }
  const tags = selectTags(changedPaths(option('--base') ?? base()), JSON.parse(readFileSync(areasFile, 'utf8')));
  if (tags.length > 0) console.log(tags.join('|'));
}
