#!/usr/bin/env node
// Injects regions of the compiled Banking code (tests/Banking) into the fenced blocks of skills and docs (ADR-0014).
// Syntax: scripts/lib/snippets.mjs. Usage: node scripts/snippets.mjs [--check]
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { repoRoot } from './lib/paths.mjs';
import { walk } from './lib/walk.mjs';
import { extractRegions, renderSnippet, injectSnippets, projectLabel } from './lib/snippets.mjs';

// MODERATO_REPO_ROOT: the tests run the script against a temporary copy, never the real repo.
const root = process.env.MODERATO_REPO_ROOT ?? repoRoot(import.meta.url);
const check = process.argv.includes('--check');
const errors = [];

const sourceRoot = 'tests/Banking';
const sources = walk(join(root, sourceRoot), { skip: ['bin', 'obj', 'openapi'] }).map((f) => `${sourceRoot}/${f}`);
const projectDirs = new Set(sources.filter((f) => f.endsWith('.csproj')).map((f) => f.slice(0, f.lastIndexOf('/'))));
const snippets = new Map();
for (const file of sources.filter((f) => /\.(cs|csproj|props|targets)$/.test(f))) {
  const { regions, errors: fileErrors } = extractRegions(readFileSync(join(root, file), 'utf8'));
  errors.push(...fileErrors.map((e) => `${file}: ${e}`));
  for (const [name, { lines, flags }] of regions) {
    if (snippets.has(name)) errors.push(`${file}: region ${name} is also defined in ${snippets.get(name).file}`);
    else snippets.set(name, { file, text: renderSnippet(lines, projectLabel(file, projectDirs), flags, name) });
  }
}

const docs = walk(root, { skip: ['.git', 'node_modules', '.nuget-local-packages', 'samples', 'artifacts', 'bin', 'obj'] }).filter((f) => f.endsWith('.md'));
const used = new Set();
const outdated = [];
for (const file of docs) {
  const current = readFileSync(join(root, file), 'utf8');
  const result = injectSnippets(current, (name) => snippets.get(name)?.text);
  result.used.forEach((n) => used.add(n));
  errors.push(...result.missing.map((n) => `${file}: snippet ${n} is defined by no region in ${sourceRoot}`));
  if (result.text === current) continue;
  outdated.push(file);
  if (!check) writeFileSync(join(root, file), result.text);
}
for (const [name, { file }] of snippets)
  if (!used.has(name)) errors.push(`${file}: region ${name} is used by no doc`);

if (check && outdated.length) errors.push(...outdated.map((f) => `${f}: snippets drifted from ${sourceRoot}. Run: node scripts/snippets.mjs`));
if (errors.length) { console.error(`Snippets:\n- ${errors.join('\n- ')}`); process.exit(1); }
console.log(check || !outdated.length ? `Snippets up to date (${snippets.size}).` : `Snippets written: ${outdated.join(', ')}`);
