// @vitest-environment node
import { cpSync, existsSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { build } from 'vite';
import { afterEach, describe, expect, it } from 'vitest';
import { moderatoI18n } from '../src/vite.js';

const valid = fileURLToPath(new URL('./fixtures/valid/', import.meta.url));

describe('the Vite plugin', () => {
  let work = '';
  afterEach(() => {
    rmSync(work, { recursive: true, force: true });
  });

  function project(): string {
    work = mkdtempSync(join(tmpdir(), 'moderato-i18n-vite-'));
    cpSync(valid, work, { recursive: true });
    writeFileSync(
      join(work, 'index.ts'),
      "import en from './src/locales/en.json';\nexport default en;\n",
    );
    return work;
  }

  const run = (root: string) =>
    build({
      root,
      logLevel: 'silent',
      plugins: [moderatoI18n()],
      build: { write: false, lib: { entry: join(root, 'index.ts'), formats: ['es'] } },
    });

  it('emits the typed messages of the base language when the build starts', async () => {
    const root = project();
    await run(root);
    const out = join(root, 'src/locales/messages.gen.ts');
    expect(existsSync(out)).toBe(true);
    expect(readFileSync(out, 'utf8')).toContain("'accounts.count': { count: number };");
  });

  it('fails the build on an invalid base message', async () => {
    const root = project();
    writeFileSync(join(root, 'src/locales/en.json'), JSON.stringify({ broken: 'Hi {name' }));
    await expect(run(root)).rejects.toThrow(/'broken' at 3/);
  });
});

describe('the noscript message', () => {
  let work = '';
  afterEach(() => {
    rmSync(work, { recursive: true, force: true });
  });

  it('asks to turn on JavaScript in every app language of languages.json', async () => {
    work = mkdtempSync(join(tmpdir(), 'moderato-i18n-noscript-'));
    cpSync(valid, join(work, 'web'), { recursive: true });
    writeFileSync(join(work, 'languages.json'), JSON.stringify({ base: 'en', extra: ['nl'] }));
    writeFileSync(
      join(work, 'web/index.html'),
      '<!doctype html><html><head></head><body><div id="root"></div></body></html>',
    );

    const output = (await build({
      root: join(work, 'web'),
      logLevel: 'silent',
      plugins: [moderatoI18n()],
      build: { write: false },
    })) as { output: { fileName: string; source?: unknown }[] };
    const html = String(output.output.find((o) => o.fileName === 'index.html')?.source);

    expect(html).toMatch(
      /<body>\s*<noscript>\s*<p lang="en">Turn on JavaScript to use this app.<\/p>\s*<p lang="nl">Zet JavaScript aan om deze app te gebruiken.<\/p>\s*<\/noscript>/,
    );
  });
});
