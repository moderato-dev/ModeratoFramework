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
  Array.from({ length: size }, () => String.fromCharCode(33 + Math.floor(Math.random() * 90))).join('');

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
    expect(formatReport(result)).toMatch(/✗ dist\/assets\/\*\.js: \d+\.\d kB gzip > 1 kB \(2 files\)/);
  });

  it('fails when a budget matches nothing, so a renamed output is noticed', () => {
    const root = project({ budgets: [{ files: 'dist/*.js', maxGzipKb: 1 }] }, {});
    expect(checkBudget(root).entries[0]).toMatchObject({ matched: 0, ok: false });
  });

  it('runs as a CLI with an exit code', () => {
    const ok = project({ budgets: [{ files: 'dist/*.js', maxGzipKb: 5 }] }, { 'dist/x.js': 'x' });
    expect(main(['--cwd', ok])).toBe(0);
    expect(main(['--cwd', join(ok, 'missing')])).toBe(1);
  });
});
