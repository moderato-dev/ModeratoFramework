#!/usr/bin/env node
// Generates /llms.txt: a compact index of all docs for any AI tool (ADR-0014).
// Usage: node scripts/build-llms-txt.mjs [--check]
import { readFileSync, writeFileSync, readdirSync, existsSync } from 'node:fs';
import { join } from 'node:path';
import { repoRoot, relPosix } from './lib/paths.mjs';
import { walk } from './lib/walk.mjs';
import { parseFrontmatter, markdownTitle, sameIgnoringEol, matchEol } from './lib/frontmatter.mjs';
import { isReference, isAdr } from './lib/classify.mjs';

const root = repoRoot(import.meta.url);
const check = process.argv.includes('--check');
const { version } = JSON.parse(readFileSync(join(root, 'version.json'), 'utf8'));
const title = (rel) => markdownTitle(readFileSync(join(root, rel), 'utf8'), rel);

const lines = [
  '# Moderato',
  '',
  `> Framework for .NET 11, React and Azure business apps. Version ${version}. Conventions live in Claude Code skills; decisions in ADRs.`,
  '',
  '## Start',
  '- [README](README.md): parts and principles',
  '- [Docs map](docs/README.md): where each kind of fact lives',
  '',
  '## Skills',
];
const pluginsDir = join(root, 'claude/plugins');
for (const plugin of readdirSync(pluginsDir).sort()) {
  const skillsDir = join(pluginsDir, plugin, 'skills');
  if (!existsSync(skillsDir)) continue;
  for (const skill of readdirSync(skillsDir).sort()) {
    const file = join(skillsDir, skill, 'SKILL.md');
    const { name, description } = parseFrontmatter(readFileSync(file, 'utf8'));
    lines.push(`- [${plugin}/${name}](${relPosix(root, file)}): ${description}`);
  }
}
lines.push('', '## References');
for (const file of walk(pluginsDir).map((f) => `claude/plugins/${f}`).filter(isReference))
  lines.push(`- [${title(file)}](${file})`);
lines.push('', '## Decisions');
for (const file of walk(join(root, 'docs/adr')).map((f) => `docs/adr/${f}`).filter(isAdr))
  lines.push(`- [${title(file)}](${file})`);
lines.push('', '## Optional', '- [Changelog](CHANGELOG.md)', '- [Evals](claude/EVALS.md)', '');

const out = lines.join('\n');
const target = join(root, 'llms.txt');
const current = existsSync(target) ? readFileSync(target, 'utf8') : '';
if (sameIgnoringEol(out, current)) console.log('llms.txt up to date.');
else if (check) { console.error('llms.txt is outdated. Run: node scripts/build-llms-txt.mjs'); process.exit(1); }
else { writeFileSync(target, matchEol(out, current)); console.log('llms.txt written.'); }
