import { readdirSync, statSync } from 'node:fs';
import { join } from 'node:path';
import { toPosix } from './paths.mjs';

// Agent worktrees are gitignored full repo copies: never part of this checkout.
const alwaysSkipped = new Set(['.claude/worktrees']);

/** All files under `root` as sorted root-relative POSIX paths. */
export function walk(root, { skip = [] } = {}) {
  const out = [];
  const visit = (dir) => {
    for (const name of readdirSync(dir)) {
      if (skip.includes(name)) continue;
      const p = join(dir, name);
      if (alwaysSkipped.has(toPosix(p.slice(root.length + 1)))) continue;
      if (statSync(p).isDirectory()) visit(p);
      else out.push(toPosix(p.slice(root.length + 1)));
    }
  };
  visit(root);
  return out.sort();
}
