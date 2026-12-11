import { readdirSync, readFileSync, statSync } from 'node:fs';
import { join, relative, sep } from 'node:path';
import { gzipSync } from 'node:zlib';

/** `size-budget.json`: `{ "budgets": [{ "files": "dist/assets/*.js", "maxGzipKb": 150 }] }`. */
export interface BudgetFile {
  budgets: { files: string; maxGzipKb: number }[];
}

export interface BudgetEntry {
  files: string;
  maxGzipKb: number;
  gzipKb: number;
  matched: number;
  ok: boolean;
}

export interface BudgetResult {
  ok: boolean;
  entries: BudgetEntry[];
}

/** `*` matches within one path segment, `**` across segments. */
function toRegExp(glob: string): RegExp {
  const pattern = glob
    .split('/')
    .map((part) =>
      part === '**' ? '(?:.+/)?' : `${part.replace(/[.+^${}()|[\]\\]/g, '\\$&').replace(/\*/g, '[^/]*')}/`,
    )
    .join('')
    .replace(/\/$/, '')
    .replace(/\(\?:\.\+\/\)\?\//g, '(?:.+/)?');
  return new RegExp(`^${pattern}$`);
}

function listFiles(root: string, dir = root): string[] {
  let names: string[];
  try {
    names = readdirSync(dir);
  } catch {
    return [];
  }
  return names.flatMap((name) => {
    const path = join(dir, name);
    return statSync(path).isDirectory() ? listFiles(root, path) : [relative(root, path).split(sep).join('/')];
  });
}

export function checkBudget(cwd: string): BudgetResult {
  const budget = JSON.parse(readFileSync(join(cwd, 'size-budget.json'), 'utf8')) as BudgetFile;
  const files = listFiles(cwd).filter((f) => !f.startsWith('node_modules/'));
  const entries = budget.budgets.map(({ files: glob, maxGzipKb }) => {
    const matcher = toRegExp(glob);
    const matched = files.filter((f) => matcher.test(f));
    const bytes = matched.reduce((sum, f) => sum + gzipSync(readFileSync(join(cwd, f)), { level: 9 }).length, 0);
    const gzipKb = bytes / 1024;
    return { files: glob, maxGzipKb, gzipKb, matched: matched.length, ok: matched.length > 0 && gzipKb <= maxGzipKb };
  });
  return { ok: entries.every((e) => e.ok), entries };
}

export function formatReport({ entries }: BudgetResult): string {
  return entries
    .map((e) =>
      e.matched === 0
        ? `✗ ${e.files}: no files match (build first, or fix the pattern)`
        : `${e.ok ? '✓' : '✗'} ${e.files}: ${e.gzipKb.toFixed(1)} kB gzip ${e.ok ? '≤' : '>'} ${String(e.maxGzipKb)} kB (${String(e.matched)} file${e.matched === 1 ? '' : 's'})`,
    )
    .join('\n');
}

/** `moderato-size [--cwd <dir>]` → exit 0 within budget, 1 otherwise. */
export function main(argv: readonly string[]): number {
  const index = argv.indexOf('--cwd');
  const cwd = index >= 0 ? (argv[index + 1] ?? process.cwd()) : process.cwd();
  try {
    const result = checkBudget(cwd);
    console.log(formatReport(result));
    return result.ok ? 0 : 1;
  } catch (error) {
    console.error(`moderato-size: ${error instanceof Error ? error.message : String(error)}`);
    return 1;
  }
}
