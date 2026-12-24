import { mkdirSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';

const files = {
  'version.json': '{ "version": "0.0.0-dev" }\n',
  'README.md': '# Readme\n',
  'CHANGELOG.md': '# Changelog\n',
  'docs/README.md': '# Docs\n',
  'docs/adr/0001-first.md': '# ADR-0001: First\n',
  'claude/EVALS.md': '# Evals\n',
  'claude/plugins/p/skills/s/SKILL.md': '---\nname: s\ndescription: Use for s.\n---\n# S\n',
  'claude/plugins/p/skills/s/references/r.md': '# Reference R\n',
  'claude/plugins/p/skills/s/references/components.md': '# UI components\n\n- [Chip](components/Chip.md): A short label.\n',
  'claude/plugins/p/skills/s/references/components/Chip.md': '# Chip\n',
};

/** Writes the smallest repository the AI index (llms.txt) can be made from; `changes` adds files, or leaves one out with `null`. */
export function writeLlmsRepo(repo, changes = {}) {
  for (const [file, text] of Object.entries({ ...files, ...changes })) {
    if (text === null)
      continue;

    mkdirSync(dirname(join(repo, file)), { recursive: true });
    writeFileSync(join(repo, file), text);
  }
}
