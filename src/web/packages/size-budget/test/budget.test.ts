import { mkdirSync, mkdtempSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { describe, expect, it } from 'vitest';
import { checkBudget, formatReport, main } from '../src/index.js';

function project(budget: unknown, files: Record<string, string>) {
  const root = mkdtempSync(join(tmpdir(), 'size-budget-'));
  writeFileSync(join(root, 'size-budget.json'), JSON.stringify(budget));
  for (const [path, content] of Object.entries(files)) {
    mkdirSync(join(root, path, '..'), { recursive: true });
    writeFileSync(join(root, path), content);
  }
  return root;
}

const random = (size: number) =>
  Array.from({ length: size }, () => String.fromCharCode(33 + Math.floor(Math.random() * 90))).join(
    '',
  );

describe('The size budget', () => {
  it('passes when every matched file stays under its gzipped limit', () => {
    const root = project(
      { budgets: [{ files: 'dist/assets/*.js', maxGzipKb: 10 }] },
      { 'dist/assets/index-a1.js': 'x'.repeat(50_000) },
    );
    const result = checkBudget(root);
    expect(result.ok).toBe(true);
    expect(result.entries[0]).toMatchObject({ files: 'dist/assets/*.js', matched: 1, ok: true });
  });

  it('fails when the total of the matched files is over the limit', () => {
    const root = project(
      { budgets: [{ files: 'dist/assets/*.js', maxGzipKb: 1 }] },
      { 'dist/assets/a.js': random(2000), 'dist/assets/b.js': random(2000) },
    );
    const result = checkBudget(root);
    expect(result.ok).toBe(false);
    expect(formatReport(result)).toMatch(
      /✗ dist\/assets\/\*\.js: \d+\.\d kB gzip > 1 kB \(2 files\)/,
    );
  });

  it('applies a limit to each matched file when the budget says "each"', () => {
    const files = {
      'dist/assets/APage-1.js': random(1500),
      'dist/assets/BPage-2.js': random(1500),
      'dist/assets/CPage-3.js': random(1500),
    };
    const total = project({ budgets: [{ files: 'dist/assets/*Page-*.js', maxGzipKb: 2 }] }, files);
    const each = project(
      { budgets: [{ files: 'dist/assets/*Page-*.js', maxGzipKb: 2, each: true }] },
      files,
    );

    expect(checkBudget(total).ok).toBe(false);
    const result = checkBudget(each);
    expect(result.ok).toBe(true);
    expect(formatReport(result)).toMatch(
      /✓ dist\/assets\/\*Page-\*\.js: largest \d+\.\d kB gzip ≤ 2 kB each \(3 files\)/,
    );
  });

  it('measures the files as one when the budget says "together": a library built with one file per component', () => {
    const code = random(2000);
    const files = { 'dist/A.js': code, 'dist/B.js': code };
    const total = project({ budgets: [{ files: 'dist/*.js', maxGzipKb: 2 }] }, files);
    const together = project(
      { budgets: [{ files: 'dist/*.js', maxGzipKb: 2, together: true }] },
      files,
    );

    expect(checkBudget(total).ok).toBe(false);
    const result = checkBudget(together);
    expect(result.ok).toBe(true);
    expect(formatReport(result)).toMatch(
      /✓ dist\/\*\.js: together \d+\.\d kB gzip ≤ 2 kB \(2 files\)/,
    );
  });

  it('names the files over an "each" limit', () => {
    const root = project(
      { budgets: [{ files: 'dist/*.js', maxGzipKb: 1, each: true }] },
      { 'dist/small.js': 'x', 'dist/big.js': random(3000) },
    );
    const result = checkBudget(root);
    expect(result.ok).toBe(false);
    expect(formatReport(result)).toContain('dist/big.js');
    expect(formatReport(result)).not.toContain('dist/small.js');
  });

  it('fails when a budget matches nothing, so a renamed output is noticed', () => {
    const root = project({ budgets: [{ files: 'dist/*.js', maxGzipKb: 1 }] }, {});
    expect(checkBudget(root).entries[0]).toMatchObject({ matched: 0, ok: false });
  });

  it('passes an optional budget that matches nothing yet, and says so (#205)', () => {
    const budget = {
      budgets: [{ files: 'dist/*Page-*.js', maxGzipKb: 1, each: true, optional: true }],
    };
    const fresh = checkBudget(project(budget, { 'dist/index-1.js': 'x' }));
    expect(fresh.ok).toBe(true);
    expect(formatReport(fresh)).toBe('✓ dist/*Page-*.js: no files yet (optional)');

    const grown = checkBudget(project(budget, { 'dist/OrdersPage-1.js': random(3000) }));
    expect(grown.ok).toBe(false);
    expect(formatReport(grown)).toContain('dist/OrdersPage-1.js');
  });

  it('measures the first load of a page: its module scripts and preloads, whatever the chunks are called (#205)', () => {
    const budget = { budgets: [{ files: 'dist/index.html', maxGzipKb: 3, initial: true }] };
    const html = `<script src="/check.js"></script>
      <script type="module" crossorigin src="/assets/index-1.js"></script>
      <link rel="modulepreload" crossorigin href="/assets/routes-1.js">
      <link rel="stylesheet" href="/assets/index-1.css">`;
    const files = {
      'dist/index.html': html,
      'dist/assets/index-1.js': random(1500),
      'dist/assets/LazyPage-1.js': random(9000),
    };
    const small = checkBudget(project(budget, { ...files, 'dist/assets/routes-1.js': 'x' }));
    expect(small.ok).toBe(true);
    expect(formatReport(small)).toMatch(
      /✓ dist\/index\.html: first load \d\.\d kB gzip ≤ 3 kB \(2 files\)/,
    );

    const grown = project(budget, { ...files, 'dist/assets/routes-1.js': random(3000) });
    expect(checkBudget(grown).ok).toBe(false);
    expect(checkBudget(project(budget, {})).ok).toBe(false);
  });

  it('measures the stylesheets of the first load apart, without those of a lazy page or an earlier build (#344)', () => {
    const budget = {
      budgets: [
        { files: 'dist/index.html', maxGzipKb: 3, initial: 'styles' },
        { files: 'dist/assets/*.css', maxGzipKb: 3, each: true },
      ],
    };
    const files = {
      'dist/index.html': `<script type="module" src="/assets/index-1.js"></script>
        <link rel="stylesheet" crossorigin href="/assets/index-1.css">`,
      'dist/assets/index-1.js': random(9000),
      'dist/assets/index-1.css': random(1500),
      'dist/assets/EditorPage-1.css': random(1500),
    };
    const lazy = checkBudget(project(budget, files));
    expect(lazy.ok).toBe(true);
    expect(formatReport(lazy)).toMatch(/first load styles \d\.\d kB gzip ≤ 3 kB \(1 file\)/);

    const atStart = project(budget, { ...files, 'dist/assets/index-1.css': random(5000) });
    expect(checkBudget(atStart).entries[0]).toMatchObject({ ok: false, matched: 1 });
    const later = project(budget, { ...files, 'dist/assets/EditorPage-1.css': random(5000) });
    expect(checkBudget(later).entries[1]?.over).toEqual(['dist/assets/EditorPage-1.css']);
  });

  it('runs as a CLI with an exit code', () => {
    const ok = project({ budgets: [{ files: 'dist/*.js', maxGzipKb: 5 }] }, { 'dist/x.js': 'x' });
    expect(main(['--cwd', ok])).toBe(0);
    expect(main(['--cwd', join(ok, 'missing')])).toBe(1);
  });
});
