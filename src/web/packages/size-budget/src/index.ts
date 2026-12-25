import { readdirSync, readFileSync, statSync } from 'node:fs';
import { dirname, join, relative, sep } from 'node:path';
import { gzipSync } from 'node:zlib';

const maxGzipLevel = 9;
const bytesPerKb = 1024;

/**
 * `size-budget.json`. A limit is for the sum of the matched files, with `each` for every file, with `together` for the
 * files gzipped as one (a library with one file per component), with `initial` for what an HTML page loads first:
 * its scripts (`true`) or its stylesheets (`"styles"`). A budget that matches nothing fails, unless `optional`.
 */
export interface BudgetFile {
  budgets: {
    files: string;
    maxGzipKb: number;
    each?: boolean;
    together?: boolean;
    optional?: boolean;
    initial?: boolean | 'styles';
  }[];
}

export interface BudgetEntry {
  files: string;
  maxGzipKb: number;
  each: boolean;
  together: boolean;
  optional: boolean;
  initial: boolean | 'styles';
  /** The sum of the matched files, or the largest one when `each`. */
  gzipKb: number;
  /** `each` only: the matched files over the limit. */
  over: string[];
  matched: number;
  ok: boolean;
}

export interface BudgetResult {
  ok: boolean;
  entries: BudgetEntry[];
}

// `*` matches within one path segment, `**` across segments.
function toRegExp(glob: string): RegExp {
  const pattern = glob
    .split('/')
    .map((part) =>
      part === '**'
        ? '(?:.+/)?'
        : `${part.replace(/[.+^${}()|[\]\\]/g, '\\$&').replace(/\*/g, '[^/]*')}/`,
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
    return statSync(path).isDirectory()
      ? listFiles(root, path)
      : [relative(root, path).split(sep).join('/')];
  });
}

const FIRST_SCRIPT = /\b(?:type="module"|rel="modulepreload")/;
const FIRST_STYLE = /\brel="stylesheet"/;

function firstLoad(cwd: string, page: string, kind: RegExp): string[] {
  const html = readFileSync(join(cwd, page), 'utf8');
  return [...html.matchAll(/<(?:script|link)\b[^>]*>/g)]
    .map(([tag]) => tag)
    .filter((tag) => kind.test(tag))
    .flatMap((tag) => /\b(?:src|href)="([^"]+)"/.exec(tag)?.[1] ?? [])
    .map((url) => join(dirname(page), url));
}

export function checkBudget(cwd: string): BudgetResult {
  const budget = JSON.parse(readFileSync(join(cwd, 'size-budget.json'), 'utf8')) as BudgetFile;
  const files = listFiles(cwd).filter((f) => !f.startsWith('node_modules/'));
  const entries = budget.budgets.map(
    ({
      files: glob,
      maxGzipKb,
      each = false,
      together = false,
      optional = false,
      initial = false,
    }) => {
      const matcher = toRegExp(glob);
      const pages = files.filter((f) => matcher.test(f));
      const kind = initial === 'styles' ? FIRST_STYLE : FIRST_SCRIPT;
      const matched = initial ? pages.flatMap((page) => firstLoad(cwd, page, kind)) : pages;
      const contents = matched.map((f) => ({ file: f, content: readFileSync(join(cwd, f)) }));
      const measured =
        together && contents.length > 0
          ? [{ file: glob, content: Buffer.concat(contents.map((c) => c.content)) }]
          : contents;
      const sizes = measured.map(({ file, content }) => ({
        file,
        kb: gzipSync(content, { level: maxGzipLevel }).length / bytesPerKb,
      }));
      const gzipKb = each
        ? Math.max(0, ...sizes.map((s) => s.kb))
        : sizes.reduce((sum, s) => sum + s.kb, 0);
      const over = each ? sizes.filter((s) => s.kb > maxGzipKb).map((s) => s.file) : [];
      return {
        files: glob,
        maxGzipKb,
        each,
        together,
        optional,
        initial,
        gzipKb,
        over,
        matched: matched.length,
        ok: (matched.length > 0 || optional) && gzipKb <= maxGzipKb,
      };
    },
  );
  return { ok: entries.every((e) => e.ok), entries };
}

export function formatReport({ entries }: BudgetResult): string {
  return entries
    .map((e) =>
      e.matched === 0
        ? e.optional
          ? `✓ ${e.files}: no files yet (optional)`
          : `✗ ${e.files}: no files match (build first, or fix the pattern)`
        : `${e.ok ? '✓' : '✗'} ${e.files}: ${e.each ? 'largest ' : ''}${e.together ? 'together ' : ''}${e.initial ? `first load ${e.initial === 'styles' ? 'styles ' : ''}` : ''}${e.gzipKb.toFixed(1)} kB gzip ${e.ok ? '≤' : '>'} ${String(e.maxGzipKb)} kB${e.each ? ' each' : ''} (${String(e.matched)} file${e.matched === 1 ? '' : 's'})${e.over.length > 0 ? `: over: ${e.over.join(', ')}` : ''}`,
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
