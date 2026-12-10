#!/usr/bin/env node
// Documentation checks (ADR-0014): links, sizes, ADR index, llms.txt, versions.
// Usage: node scripts/docs-check.mjs
import { readFileSync, readdirSync, existsSync } from 'node:fs';
import { join, dirname } from 'node:path';
import { execFileSync } from 'node:child_process';
import { repoRoot } from './lib/paths.mjs';
import { walk } from './lib/walk.mjs';
import { lineCount, normalizeEol } from './lib/frontmatter.mjs';
import { isSizeLimitedReference } from './lib/classify.mjs';

const root = repoRoot(import.meta.url);
const errors = [];
const md = walk(root, { skip: ['.git', 'node_modules'] }).filter((f) => f.endsWith('.md'));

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

// Generated files and versions
for (const script of ['build-llms-txt.mjs', 'sync-version.mjs']) {
  try { execFileSync(process.execPath, [join(root, 'scripts', script), '--check'], { stdio: 'pipe' }); }
  catch (e) { errors.push(`${script}: ${(e.stderr ?? e.message).toString().trim()}`); }
}

if (errors.length) { console.error(`Docs check failed:\n- ${errors.join('\n- ')}`); process.exit(1); }
console.log(`Docs check passed (${md.length} files).`);
