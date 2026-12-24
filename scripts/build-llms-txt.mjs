#!/usr/bin/env node
// Generates /llms.txt: a compact index of all docs for any AI tool (ADR-0014). Not in git: release.yml adds it to the tag and the GitHub release.
// Usage: node scripts/build-llms-txt.mjs [--check]   --check generates in memory and writes nothing
import { readFileSync, writeFileSync, readdirSync, existsSync } from 'node:fs';
import { join } from 'node:path';
import { repoRoot, relPosix } from './lib/paths.mjs';
import { walk } from './lib/walk.mjs';
import { parseFrontmatter, markdownTitle } from './lib/frontmatter.mjs';
import { isReference, isComponentPage, isAdr } from './lib/classify.mjs';

const root = process.env.MODERATO_REPO_ROOT ?? repoRoot(import.meta.url);
const check = process.argv.includes('--check');
const { version } = JSON.parse(readFileSync(join(root, 'version.json'), 'utf8'));
const title = (rel) => markdownTitle(readFileSync(join(root, rel), 'utf8'), rel);

const problems = [];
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
    if (!name || !description) problems.push(`${relPosix(root, file)}: no name or description`);
    lines.push(`- [${plugin}/${name}](${relPosix(root, file)}): ${description}`);
  }
}
lines.push('', '## References');
for (const file of walk(pluginsDir).map((f) => `claude/plugins/${f}`).filter((f) => isReference(f) && !isComponentPage(f)))
  lines.push(`- [${title(file)}](${file})`);
// The component catalogue (component-docs.mjs), one line per component, its links made relative to the root.
lines.push('', '## Components');
for (const file of walk(pluginsDir).map((f) => `claude/plugins/${f}`).filter((f) => f.endsWith('/references/components.md')))
  for (const [, name, page, text] of readFileSync(join(root, file), 'utf8').matchAll(/^- \[(\w+)\]\((components\/\w+\.md)\): (.+)$/gm))
    lines.push(`- [${name}](${file.replace(/components\.md$/, page)}): ${text}`);
lines.push('', '## Decisions');
for (const file of walk(join(root, 'docs/adr')).map((f) => `docs/adr/${f}`).filter(isAdr))
  lines.push(`- [${title(file)}](${file})`);
lines.push('', '## Optional', '- [Changelog](CHANGELOG.md)', '- [Evals](claude/EVALS.md)', '');

const out = lines.join('\n');
for (const [, link] of out.matchAll(/\]\(([^)]+)\)/g))
  if (link.includes('\\') || !existsSync(join(root, link))) problems.push(`broken link ${link}`);
for (const [, section] of out.matchAll(/^## (.+)\n(?!- )/gm))
  problems.push(`section ${section} is empty`);

if (problems.length) { console.error(`llms.txt cannot be generated:\n- ${problems.join('\n- ')}`); process.exit(1); }
if (check) console.log('llms.txt can be generated.');
else { writeFileSync(join(root, 'llms.txt'), out); console.log('llms.txt written.'); }
