// @vitest-environment node
import { mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { runInNewContext } from 'node:vm';
import { build } from 'vite';
import { afterEach, describe, expect, it } from 'vitest';
import { browserslistToEsbuild, moderatoBrowserSupport } from '../../src/vite/index.js';

const chrome =
  'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/150.0.0.0 Safari/537.36';
const oldChrome =
  'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/90.0.0.0 Safari/537.36';
const ie11 = 'Mozilla/5.0 (Windows NT 10.0; WOW64; Trident/7.0; rv:11.0) like Gecko';

describe('The browser support plugin', () => {
  let work = '';
  afterEach(() => {
    rmSync(work, { recursive: true, force: true });
  });

  async function run(
    browserslist: string[],
    file: 'package.json' | '.browserslistrc' = 'package.json',
  ) {
    work = mkdtempSync(join(tmpdir(), 'moderato-browser-support-'));
    const inPackage = file === 'package.json';
    writeFileSync(
      join(work, 'package.json'),
      JSON.stringify({ name: 'app', ...(inPackage ? { browserslist } : {}) }),
    );
    if (!inPackage) {
      writeFileSync(join(work, file), ['# The supported browsers', ...browserslist].join('\n'));
    }
    writeFileSync(join(work, 'languages.json'), JSON.stringify({ base: 'en', extra: ['nl'] }));
    writeFileSync(
      join(work, 'index.html'),
      '<!doctype html><html><head><title>App</title></head><body></body></html>',
    );
    const output = (await build({
      root: work,
      logLevel: 'silent',
      plugins: [moderatoBrowserSupport()],
      build: { write: false },
    })) as { output: { fileName: string; source?: unknown; code?: string }[] };
    const files = new Map(output.output.map((o) => [o.fileName, o.code ?? String(o.source)]));
    return (name: string) => files.get(name) ?? '';
  }

  function check(script: string, userAgent: string): string | undefined {
    let target: string | undefined;
    runInNewContext(script, {
      navigator: { userAgent },
      location: { replace: (to: string) => (target = to) },
    });
    return target;
  }

  it.each(['.browserslistrc', 'package.json'] as const)(
    'emits a check from the list in %s that lets supported browsers through and sends others away',
    async (source) => {
      const file = await run(['chrome >= 120'], source);
      const script = file('browser-check.js');

      expect(check(script, chrome)).toBeUndefined();
      expect(check(script, oldChrome)).toBe('/unsupported.html');
      expect(check(script, ie11)).toBe('/unsupported.html');
    },
  );

  it('gives the build target of the list in .browserslistrc', async () => {
    await run(['chrome >= 120'], '.browserslistrc');

    expect(browserslistToEsbuild(undefined, { path: work })).toEqual(['chrome120']);
  });

  it('puts the check and the nomodule safety net first in the head, as files (the CSP blocks inline scripts)', async () => {
    const html = (await run(['chrome >= 120']))('index.html');

    expect(html).toMatch(
      /<head>\s*<script src="\/browser-check.js"><\/script>\s*<script nomodule src="\/unsupported.js"><\/script>/,
    );
    expect(html).not.toMatch(/<script>/);
  });

  it('emits an unsupported page that lists the supported browsers in every app language', async () => {
    const file = await run(['chrome >= 120', 'firefox >= 130']);
    const page = file('unsupported.html');

    expect(page).toContain('Chrome 120');
    expect(page).toContain('Firefox 130');
    expect(page).toContain('lang="en"');
    expect(page).toContain('This browser is not supported');
    expect(page).toContain('lang="nl"');
    expect(page).toContain('Deze browser wordt niet ondersteund');
    expect(page).not.toMatch(/<script/);
    expect(file('unsupported.js')).toContain("location.replace('/unsupported.html')");
  });
});
