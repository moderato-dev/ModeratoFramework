#!/usr/bin/env node
// Builds the public documentation site (ADR-0016) into artifacts/docs-site/: every row of docs-site/sections.mjs, from the tree as it is.
//   node scripts/docs-site.mjs    fails when a page misses `noindex` or the site is too big for GitHub Pages
// The version comes from version.json: the tag of a release carries the real one.
import { spawnSync } from 'node:child_process';
import { cpSync, globSync, mkdirSync, readFileSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { sections } from '../docs-site/sections.mjs';
import { sectionProblems, siteProblems, withVersion } from './lib/docs-site.mjs';
import { repoRoot, toPosix } from './lib/paths.mjs';

const root = repoRoot(import.meta.url);
const site = join(root, 'artifacts', 'docs-site');
const { version } = JSON.parse(readFileSync(join(root, 'version.json'), 'utf8'));

failOn(sectionProblems(sections));
rmSync(site, { recursive: true, force: true });
mkdirSync(site, { recursive: true });

const env = { ...process.env, STORYBOOK_DISABLE_TELEMETRY: '1', TURBO_TELEMETRY_DISABLED: '1' };
// Short paths first, so a section never overwrites the one inside it.
for (const { path, command, output } of sections.toSorted((a, b) => a.path.length - b.path.length)) {
  if (command && spawnSync(command, { cwd: root, env, stdio: 'inherit', shell: true }).status !== 0) failOn([`${path}: "${command}" failed`]);
  cpSync(join(root, output), join(site, path), { recursive: true });
}

const home = join(site, 'index.html');
writeFileSync(home, withVersion(readFileSync(home, 'utf8'), version));

const files = globSync('**/*', { cwd: site, withFileTypes: true }).filter((entry) => entry.isFile()).map((entry) => join(entry.parentPath, entry.name));
const bytes = files.reduce((sum, file) => sum + statSync(file).size, 0);
const pages = files.filter((file) => file.endsWith('.html')).map((file) => ({ file: toPosix(file.slice(site.length + 1)), html: readFileSync(file, 'utf8') }));
failOn(siteProblems({ pages, bytes }));
console.log(`docs-site: ${version}, ${pages.length} pages, ${Math.round(bytes / 1e6)} MB in artifacts/docs-site/`);

function failOn(problems) {
  if (problems.length === 0) return;
  console.error(problems.join('\n'));
  process.exit(1);
}
