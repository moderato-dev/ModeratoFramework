#!/usr/bin/env node
// Generates /llms.txt: a compact index of all docs for any AI tool (ADR-0014).
// Usage: node scripts/build-llms-txt.mjs [--check]
import { readFileSync, writeFileSync, readdirSync, existsSync, statSync } from 'node:fs';
import { join, relative } from 'node:path';

const root = new URL('..', import.meta.url).pathname;
const check = process.argv.includes('--check');
const { version } = JSON.parse(readFileSync(join(root, 'version.json'), 'utf8'));
const rel = (p) => relative(root, p);
const walk = (dir) => readdirSync(dir).flatMap((f) => {
  const p = join(dir, f);
  return statSync(p).isDirectory() ? walk(p) : [p];
});
const title = (p) => (readFileSync(p, 'utf8').match(/^# (.+)$/m)?.[1] ?? rel(p)).trim();
const frontmatter = (p) => {
  const fm = readFileSync(p, 'utf8').match(/^---\n([\s\S]*?)\n---/)?.[1] ?? '';
  return { name: fm.match(/^name: (.+)$/m)?.[1], description: fm.match(/^description: (.+)$/m)?.[1] };
};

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
    const { name, description } = frontmatter(file);
    lines.push(`- [${plugin}/${name}](${rel(file)}): ${description}`);
  }
}
lines.push('', '## References');
for (const file of walk(pluginsDir).filter((f) => f.endsWith('.md') && !f.endsWith('SKILL.md') && !f.endsWith('README.md') && !f.includes('/_')).sort())
  lines.push(`- [${title(file)}](${rel(file)})`);
lines.push('', '## Decisions');
for (const file of walk(join(root, 'docs/adr')).filter((f) => /\/\d{4}-.*\.md$/.test(f) && !f.endsWith('0000-template.md')).sort())
  lines.push(`- [${title(file)}](${rel(file)})`);
lines.push('', '## Optional', '- [Changelog](CHANGELOG.md)', '- [Evals](claude/EVALS.md)', '');

const out = lines.join('\n');
const target = join(root, 'llms.txt');
const current = existsSync(target) ? readFileSync(target, 'utf8') : '';
if (out === current) console.log('llms.txt up to date.');
else if (check) { console.error('llms.txt is outdated. Run: node scripts/build-llms-txt.mjs'); process.exit(1); }
else { writeFileSync(target, out); console.log('llms.txt written.'); }
