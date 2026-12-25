// @vitest-environment node
import { createHash } from 'node:crypto';
import { existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { createBuilder, createServer } from 'vite';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { moderatoAccount } from '../src/vite/index.js';

let root: string;

const write = (path: string, text: string) => {
  mkdirSync(dirname(join(root, path)), { recursive: true });
  writeFileSync(join(root, path), text);
};
const read = (path: string) => readFileSync(join(root, 'dist', path), 'utf8');
const config = () => ({
  root,
  configFile: false as const,
  logLevel: 'silent' as const,
  plugins: [moderatoAccount({ tenantPath: '/t/{tenant}' })],
});

beforeEach(() => {
  root = mkdtempSync(join(tmpdir(), 'moderato-account-'));
  write('index.html', '<title>app</title><script type="module" src="/main.js"></script>');
  write('main.js', 'document.title = "the app";');
  write('public/color-scheme.js', 'document.title = "early </script>";\n');
  write(
    'account/index.html',
    '<head><script src="/color-scheme.js"></script></head><body><script type="module" src="/account/main.js"></script></body>',
  );
  write('account/style.css', 'body { color: red; }');
  write('account/late.js', 'export const late = "late";');
  write(
    'account/main.js',
    'import "./style.css"; import("./late.js").then(({ late }) => { document.title = late; });',
  );
});

afterEach(() => {
  rmSync(root, { recursive: true, force: true });
});

describe('the build', () => {
  it('has the app and the sign-in page with every script inline and its hash', async () => {
    const builder = await createBuilder(config());
    await builder.buildApp();

    const page = read('account/index.html');
    const scripts = [...page.matchAll(/<script[^>]*>([\s\S]*?)<\/script>/g)].map(
      ([, code]) => code,
    );
    expect(read('index.html')).toContain('/assets/');
    expect(existsSync(join(root, 'dist/color-scheme.js'))).toBe(true);
    expect(page).not.toMatch(/<script[^>]*\ssrc=/);
    expect(page).toMatch(/<link [^>]*href="\/account\/assets\/[^"]+\.css"/);
    expect(scripts).toHaveLength(2);
    expect(scripts[1]).toContain('late');
    expect(JSON.parse(read('account/script-hashes.json'))).toEqual(
      scripts.map(
        (code) =>
          `sha256-${createHash('sha256')
            .update(code ?? '')
            .digest('base64')}`,
      ),
    );
  });

  it('refuses code from elsewhere', async () => {
    write('account/index.html', '<script src="https://cdn.test/x.js"></script>');
    const builder = await createBuilder(config());

    await expect(builder.buildApp()).rejects.toThrow(/no code from elsewhere/);
  });
});

it('the dev server shows the page at its addresses, also under the path of a tenant', async () => {
  const server = await createServer({ ...config(), server: { port: 0, host: '127.0.0.1' } });
  try {
    await server.listen();
    const base = server.resolvedUrls?.local[0] ?? '';
    const bodyOf = async (path: string) => (await fetch(new URL(path, base))).text();

    for (const path of [
      'account?returnUrl=%2F',
      't/acme/account',
      'sign-in-refused',
      'account/connect-refused?error=invalid_request',
      'account/reset-password?userId=1&token=2',
    ]) {
      const [script = ''] = /\/account\/main\.js/.exec(await bodyOf(path)) ?? [];
      expect(await bodyOf(script)).toContain('late');
    }
    expect(await bodyOf('settings/account')).toContain('<title>app</title>');
  } finally {
    await server.close();
  }
});
