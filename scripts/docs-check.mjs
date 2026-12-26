#!/usr/bin/env node
// Documentation checks (ADR-0014): links, sizes, ADR index and citations, diagnostic ids, convention checks, versions, snippets, component docs, the llms.txt generator.
// Usage: node scripts/docs-check.mjs
import { readFileSync, readdirSync, existsSync } from 'node:fs';
import { join, dirname } from 'node:path';
import { execFileSync } from 'node:child_process';
import { repoRoot } from './lib/paths.mjs';
import { walk } from './lib/walk.mjs';
import { lineCount, normalizeEol } from './lib/frontmatter.mjs';
import { isSizeLimitedReference } from './lib/classify.mjs';
import { citedAdrs, citedDiagnosticIds, definedDiagnosticIds, conventionChecks, declaredErrors, definedMembers, flatErrors, oneLineMatches } from './lib/references.mjs';

const root = repoRoot(import.meta.url);
const errors = [];
const md = walk(root, { skip: ['.git', 'node_modules', '.nuget-local-packages', 'artifacts'] }).filter((f) => f.endsWith('.md'));

for (const file of md) {
  const text = readFileSync(join(root, file), 'utf8');
  const lines = lineCount(text);
  // Links
  for (const [, link] of text.matchAll(/\]\(([^)#\s]+)(?:#[^)]*)?\)/g)) {
    if (/^(https?:|mailto:)/.test(link) || link.includes('<') || link.includes('${')) continue;
    if (!existsSync(join(root, dirname(file), link))) errors.push(`${file}: broken link ${link}`);
  }
  // Sizes
  if (file.endsWith('SKILL.md') && lines > 60) errors.push(`${file}: ${lines} lines (max 60)`);
  if (isSizeLimitedReference(file) && lines > 150) errors.push(`${file}: ${lines} lines (max 150)`);
}

// ADR index lists every ADR
const adrDir = join(root, 'docs/adr');
const index = normalizeEol(readFileSync(join(adrDir, 'README.md'), 'utf8'));
for (const f of readdirSync(adrDir).filter((f) => /^\d{4}-/.test(f) && f !== '0000-template.md'))
  if (!index.includes(`(${f})`)) errors.push(`docs/adr/README.md: missing ${f}`);

// Cited ADRs exist (framework files only: samples have their own ADRs)
const adrs = new Set(readdirSync(adrDir).map((f) => f.match(/^(\d{4})-/)?.[1]).filter(Boolean));
const sources = walk(root, { skip: ['.git', 'node_modules', '.nuget-local-packages', 'samples', 'artifacts'] })
  .filter((f) => /\.(md|cs|mjs|ts|tsx|json|props|targets)$/.test(f) && !f.startsWith('docs/adr/0000'));
for (const file of sources)
  for (const n of citedAdrs(readFileSync(join(root, file), 'utf8')))
    if (!adrs.has(n)) errors.push(`${file}: cites ADR-${n}, which does not exist`);

// Diagnostic ids named in the docs exist in the code
const csharp = walk(join(root, 'src/dotnet'), { skip: ['bin', 'obj', 'node_modules'] }).filter((f) => f.endsWith('.cs'));
const definedIds = new Set(csharp.flatMap((f) => [...definedDiagnosticIds(readFileSync(join(root, 'src/dotnet', f), 'utf8'))]));
for (const file of md.filter((f) => f.startsWith('claude/') || f.startsWith('docs/')))
  for (const id of citedDiagnosticIds(readFileSync(join(root, file), 'utf8')))
    if (!definedIds.has(id)) errors.push(`${file}: names ${id}, which no analyzer or generator defines`);

// Copyable examples follow the code rules: errors bundled per aggregate (#218), Match one argument per line (MOD0108)
const frameworkErrors = new Set(csharp.flatMap((f) => [...declaredErrors(readFileSync(join(root, 'src/dotnet', f), 'utf8'))]));
for (const file of md.filter((f) => f.startsWith('claude/') || f.startsWith('src/'))) {
  const text = readFileSync(join(root, file), 'utf8');
  for (const name of flatErrors(text, frameworkErrors)) errors.push(`${file}: ${name} is no nested record of an <Aggregate>Errors class`);
  for (const line of oneLineMatches(text)) errors.push(`${file}:${line}: Match with its arguments on one line`);
}

// Every check in the convention-test table exists in Moderato.Testing.Architecture
const conventionDoc = 'claude/plugins/moderato-dotnet/skills/dotnet-testing/references/convention-tests.md';
const architecture = join(root, 'src/dotnet/Tooling/Moderato.Testing.Architecture');
const members = new Set(readdirSync(architecture).filter((f) => f.endsWith('.cs'))
  .flatMap((f) => [...definedMembers(readFileSync(join(architecture, f), 'utf8'))]));
for (const name of conventionChecks(readFileSync(join(root, conventionDoc), 'utf8')))
  if (!members.has(name)) errors.push(`${conventionDoc}: check ${name} does not exist in Moderato.Testing.Architecture`);

// The llms.txt generator works (the file itself is made at a release); versions, snippets and component docs match
for (const script of ['build-llms-txt.mjs', 'sync-version.mjs', 'snippets.mjs', 'component-docs.mjs']) {
  try { execFileSync(process.execPath, [join(root, 'scripts', script), '--check'], { stdio: 'pipe' }); }
  catch (e) { errors.push(`${script}: ${(e.stderr ?? e.message).toString().trim()}`); }
}

if (errors.length) { console.error(`Docs check failed:\n- ${errors.join('\n- ')}`); process.exit(1); }
console.log(`Docs check passed (${md.length} files).`);
