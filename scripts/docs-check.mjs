#!/usr/bin/env node
// Documentation checks (ADR-0014): links, sizes, ADR index, llms.txt, versions.
// Usage: node scripts/docs-check.mjs
import { readFileSync, readdirSync, existsSync, statSync } from 'node:fs';
import { join, dirname, relative } from 'node:path';
import { execFileSync } from 'node:child_process';

const root = new URL('..', import.meta.url).pathname;
const errors = [];
const walk = (dir) => readdirSync(dir).flatMap((f) => {
  if (f === '.git' || f === 'node_modules') return [];
  const p = join(dir, f);
  return statSync(p).isDirectory() ? walk(p) : [p];
});
const md = walk(root).filter((f) => f.endsWith('.md'));
const rel = (p) => relative(root, p);

for (const file of md) {
  const text = readFileSync(file, 'utf8');
  const lines = text.split('\n').length;
  // Links
  for (const [, link] of text.matchAll(/\]\(([^)#\s]+)(?:#[^)]*)?\)/g)) {
    if (/^(https?:|mailto:)/.test(link) || link.includes('<') || link.includes('${')) continue;
    if (!existsSync(join(dirname(file), link))) errors.push(`${rel(file)}: broken link ${link}`);
  }
  // Sizes
  if (file.endsWith('SKILL.md') && lines > 60) errors.push(`${rel(file)}: ${lines} lines (max 60)`);
  if (/\/(references|checklists|versions)\//.test(file) && lines > 150) errors.push(`${rel(file)}: ${lines} lines (max 150)`);
}

// ADR index lists every ADR
const adrDir = join(root, 'docs/adr');
const index = readFileSync(join(adrDir, 'README.md'), 'utf8');
for (const f of readdirSync(adrDir).filter((f) => /^\d{4}-/.test(f) && f !== '0000-template.md'))
  if (!index.includes(`(${f})`)) errors.push(`docs/adr/README.md: missing ${f}`);

// Generated files and versions
for (const script of ['build-llms-txt.mjs', 'sync-version.mjs']) {
  try { execFileSync('node', [join(root, 'scripts', script), '--check'], { stdio: 'pipe' }); }
  catch (e) { errors.push(`${script}: ${e.stderr.toString().trim()}`); }
}

if (errors.length) { console.error(`Docs check failed:\n- ${errors.join('\n- ')}`); process.exit(1); }
console.log(`Docs check passed (${md.length} files).`);
