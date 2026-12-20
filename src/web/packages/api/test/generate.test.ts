// @vitest-environment node
import { cpSync, existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import ts from 'typescript';
import { afterEach, beforeAll, describe, expect, it, vi } from 'vitest';
import { filterByTags, generateClient, writeClient, type GeneratedFiles } from '../src/node/generate.js';
import { main } from '../src/node/cli.js';

const fixtures = fileURLToPath(new URL('./fixtures/', import.meta.url));
const document = JSON.parse(readFileSync(join(fixtures, 'openapi.json'), 'utf8')) as Record<string, unknown>;

describe('generating the client from an OpenAPI 3.2 document', () => {
  let files: GeneratedFiles = {};
  beforeAll(async () => {
    files = await generateClient(document);
  }, 60_000);

  it('generates one function per operationId', () => {
    const banking = files['banking/banking.ts'] ?? '';
    for (const name of ['listAccounts', 'getAccount', 'renameAccount', 'openAccount', 'eligibleCustomersForAccount'])
      expect(banking).toContain(`export const ${name} = async (`);
    expect(files['index.ts']).toContain("export * from './banking/banking.js'");
  });

  it('generates a QUERY operation with method QUERY and a body', () => {
    const banking = files['banking/banking.ts'] ?? '';
    expect(banking).toMatch(/eligibleCustomersForAccount = async \(eligibleCustomersQuery: EligibleCustomersQuery,/);
    expect(banking).toContain("jsonRequestOptions('QUERY', eligibleCustomersQuery");
  });

  it('writes the two-line fetch module the generated code imports, the shell instance by default', () => {
    expect(files['fetch.ts']).toBe("export { appFetch as apiFetch } from '@moderato-dev/shell';\n");
    expect(files['banking/banking.ts']).toMatch(/import \{ apiFetch \} from '\.\.\/fetch\.js'/);
  });

  it('is deterministic', async () => {
    expect(await generateClient(document)).toEqual(files);
  });

  it('--tags keeps only those modules operations', async () => {
    const paths = document.paths as Record<string, Record<string, { tags?: string[] }>>;
    const other = {
      ...document,
      paths: {
        ...paths,
        '/other/things': {
          get: { operationId: 'ListThings', tags: ['Other'], responses: { '200': { description: 'ok' } } },
        },
      },
    };
    const all = await generateClient(other);
    expect(all['other/other.ts']).toContain('listThings');
    const only = await generateClient(other, { tags: ['Banking'] });
    expect(Object.keys(only).some((p) => p.startsWith('other/'))).toBe(false);
    expect(only['banking/banking.ts']).toContain('listAccounts');
  });
});

describe('an app without modules yet (#202)', () => {
  it('generates from a document without paths: the empty model index has nothing to rewrite', async () => {
    const empty = { openapi: '3.2.0', info: { title: 'Probe.Host | v1', version: '1.0.0' }, paths: {} };
    const files = await generateClient(empty);
    expect(Object.keys(files).sort()).toEqual(['fetch.ts', 'model/index.ts']);
  }, 60_000);
});

describe('every relative import of the generated client names its .js file (NodeNext)', () => {
  it('holds for the fixture document', async () => {
    const files = await generateClient(document);
    const imports = Object.values(files).flatMap((content) =>
      [...content.matchAll(/from '(\.\.?\/[^']*)'/g)].map((m) => m[1]),
    );
    expect(imports.length).toBeGreaterThan(0);
    expect(imports.filter((specifier) => !specifier?.endsWith('.js'))).toEqual([]);
  }, 60_000);
});

describe('the generated functions call apiFetch with the request init', () => {
  it('passes signal and idempotencyKey through, adding method and body', async () => {
    const files = await generateClient(document);
    const asModule = (code: string) => `data:text/javascript;base64,${Buffer.from(code).toString('base64')}`;
    const probe = asModule(
      'export const apiFetch = (url, init) => { (globalThis.__calls ??= []).push([url, init]); return Promise.resolve(undefined); };',
    );
    const js = ts
      .transpileModule(files['banking/banking.ts'] ?? '', { compilerOptions: { target: ts.ScriptTarget.ES2022 } })
      .outputText.replace(/'\.\.\/fetch\.js'/, `'${probe}'`);
    const generated = (await import(/* @vite-ignore */ asModule(js))) as Record<
      string,
      (...args: unknown[]) => Promise<unknown>
    >;
    const calls: [string, RequestInit & { idempotencyKey?: string }][] = [];
    (globalThis as { __calls?: typeof calls }).__calls = calls;
    const controller = new AbortController();
    await generated.renameAccount!('a1', { name: 'x' }, { signal: controller.signal, idempotencyKey: 'k1' });
    const [url, init] = calls[0]!;
    expect(url).toBe('/banking/accounts/a1');
    expect(init.signal).toBe(controller.signal);
    expect(init.idempotencyKey).toBe('k1');
    expect(init.method).toBe('PUT');
    expect(init.body).toBe('{"name":"x"}');
  });
});

describe('a feature generated for a module', () => {
  it('prunes the models no kept operation uses', async () => {
    const withOther = {
      ...document,
      components: {
        ...(document.components as Record<string, unknown>),
        schemas: {
          ...(document.components as { schemas: object }).schemas,
          Unrelated: { type: 'object', properties: {} },
        },
      },
    };
    const files = await generateClient(withOther, { tags: ['Banking'] });
    expect(Object.keys(files).some((p) => /unrelated/i.test(p))).toBe(false);
    expect(Object.keys(files).some((p) => p.startsWith('model/'))).toBe(true);
  });

  const setup = (extra: string[] = []) => {
    const work = mkdtempSync(join(tmpdir(), 'moderato-api-'));
    cpSync(join(fixtures, 'openapi.json'), join(work, 'openapi.json'));
    for (const file of extra) {
      mkdirSync(join(work, 'src/api/generated'), { recursive: true });
      writeFileSync(join(work, 'src/api/generated', file), '// moderato-api:starter\n');
      writeFileSync(join(work, 'src/api/generated/fetch.ts'), 'x\n');
    }
    return work;
  };
  const args = (work: string) => [
    '--cwd',
    work,
    '--input',
    'openapi.json',
    '--tags',
    'Nope',
    '--output',
    'src/api/generated',
  ];
  let work = '';
  afterEach(() => {
    rmSync(work, { recursive: true, force: true });
    vi.restoreAllMocks();
  });

  it('generate refuses a tag no operation carries and leaves the folder alone', async () => {
    work = setup(['index.ts']);
    const error = vi.spyOn(console, 'error').mockImplementation(() => undefined);
    expect(await main(['generate', ...args(work)])).toBe(1);
    expect(error.mock.calls.flat().join('\n')).toContain('no operation tagged Nope');
    expect(readFileSync(join(work, 'src/api/generated/index.ts'), 'utf8')).toContain('starter');
  });

  it('check passes with a warning while the folder holds the starter client', async () => {
    work = setup(['index.ts']);
    vi.stubEnv('CI', '');
    const warn = vi.spyOn(console, 'warn').mockImplementation(() => undefined);
    expect(await main(['check', ...args(work)])).toBe(0);
    expect(warn.mock.calls.flat().join('\n')).toContain('no operation tagged Nope');
    vi.unstubAllEnvs();
  });

  it('prunes models reached through a discriminator mapping or a percent-encoded reference', () => {
    const doc = {
      openapi: '3.2.0',
      info: { title: 't', version: '1' },
      paths: {
        '/a': {
          get: {
            operationId: 'GetA',
            tags: ['M'],
            responses: {
              '200': {
                description: 'ok',
                content: { 'application/json': { schema: { $ref: '#/components/schemas/Base' } } },
              },
            },
          },
        },
      },
      components: {
        schemas: {
          Base: { type: 'object', discriminator: { propertyName: 'k', mapping: { d: 'Derived' } } },
          Derived: { type: 'object', properties: { x: { $ref: '#/components/schemas/Odd%20Name' } } },
          'Odd Name': { type: 'object' },
          Other: { type: 'object' },
        },
      },
    };
    const kept = (filterByTags(doc, ['M']).components as { schemas: object }).schemas;
    expect(Object.keys(kept).sort()).toEqual(['Base', 'Derived', 'Odd Name']);
  });

  it('check fails in CI even while the folder holds the starter, so a misspelled module is found', async () => {
    work = setup(['index.ts']);
    vi.spyOn(console, 'error').mockImplementation(() => undefined);
    vi.stubEnv('CI', 'true');
    expect(await main(['check', ...args(work)])).toBe(1);
    vi.unstubAllEnvs();
  });

  it.each(['false', '0', 'FALSE', ''])('check only warns when CI is %j', async (value) => {
    work = setup(['index.ts']);
    vi.stubEnv('CI', value);
    vi.spyOn(console, 'warn').mockImplementation(() => undefined);
    expect(await main(['check', ...args(work)])).toBe(0);
    vi.unstubAllEnvs();
  });

  it('keeps a model reached through a reference into its properties', () => {
    const doc = {
      openapi: '3.2.0',
      info: { title: 't', version: '1' },
      paths: {
        '/a': {
          get: {
            operationId: 'GetA',
            tags: ['M'],
            responses: {
              '200': {
                description: 'ok',
                content: { 'application/json': { schema: { $ref: '#/components/schemas/Foo/properties/x' } } },
              },
            },
          },
        },
      },
      components: {
        schemas: { Foo: { type: 'object', properties: { x: { type: 'string' } } }, Other: { type: 'object' } },
      },
    };
    const kept = (filterByTags(doc, ['M']).components as { schemas: object }).schemas;
    expect(Object.keys(kept)).toEqual(['Foo']);
  });

  it('check fails for an empty filter when the folder is not the starter', async () => {
    work = setup();
    vi.spyOn(console, 'error').mockImplementation(() => undefined);
    expect(await main(['check', ...args(work)])).toBe(1);
  });
});

describe('path parameters', () => {
  it('a path parameter is URL-encoded', async () => {
    const files = await generateClient(document);
    const asModule = (code: string) => `data:text/javascript;base64,${Buffer.from(code).toString('base64')}`;
    const probe = asModule(
      'export const apiFetch = (url, init) => { (globalThis.__urls ??= []).push(url); return Promise.resolve(undefined); };',
    );
    const js = ts
      .transpileModule(files['banking/banking.ts'] ?? '', { compilerOptions: { target: ts.ScriptTarget.ES2022 } })
      .outputText.replace(/'\.\.\/fetch\.js'/, `'${probe}'`);
    const generated = (await import(/* @vite-ignore */ asModule(js))) as Record<
      string,
      (...args: unknown[]) => Promise<unknown>
    >;
    const urls: string[] = [];
    (globalThis as { __urls?: string[] }).__urls = urls;
    await generated.getAccount!('a/b?x=1');
    expect(urls[0]).toBe('/banking/accounts/a%2Fb%3Fx%3D1');
  });
});

describe('writing the generated folder', () => {
  let work = '';
  afterEach(() => {
    rmSync(work, { recursive: true, force: true });
  });

  it('refuses to replace a folder that is not generated', () => {
    work = mkdtempSync(join(tmpdir(), 'moderato-api-'));
    writeFileSync(join(work, 'mine.ts'), 'export const mine = 1;\n');
    expect(() => {
      writeClient(work, { 'fetch.ts': 'x\n' });
    }).toThrow(/not a generated folder/);
    expect(existsSync(join(work, 'mine.ts'))).toBe(true);
  });

  it('replaces a generated folder and creates a missing one', () => {
    work = mkdtempSync(join(tmpdir(), 'moderato-api-'));
    const folder = join(work, 'generated');
    writeClient(folder, { 'fetch.ts': 'a\n', 'old.ts': 'b\n' });
    writeClient(folder, { 'fetch.ts': 'a\n' });
    expect(existsSync(join(folder, 'old.ts'))).toBe(false);
  });
});

describe('the moderato-api CLI', () => {
  let work = '';
  afterEach(() => {
    if (work) rmSync(work, { recursive: true, force: true });
    vi.restoreAllMocks();
  });

  it('generate writes the folder and .gitattributes; check passes until the document changes', async () => {
    work = mkdtempSync(join(tmpdir(), 'moderato-api-'));
    cpSync(join(fixtures, 'openapi.json'), join(work, 'openapi.json'));
    vi.spyOn(console, 'log').mockImplementation(() => undefined);
    vi.spyOn(console, 'error').mockImplementation(() => undefined);
    const args = ['--cwd', work, '--input', 'openapi.json', '--output', 'src/api/generated'];

    expect(await main(['check', ...args])).toBe(1);
    expect(await main(['generate', ...args])).toBe(0);
    expect(existsSync(join(work, 'src/api/generated/banking/banking.ts'))).toBe(true);
    expect(readFileSync(join(work, '.gitattributes'), 'utf8')).toBe('src/api/generated/** linguist-generated\n');
    expect(await main(['generate', ...args])).toBe(0);
    expect(readFileSync(join(work, '.gitattributes'), 'utf8')).toBe('src/api/generated/** linguist-generated\n');
    expect(await main(['check', ...args])).toBe(0);
  }, 60_000);

  it('check fails when the document changes', async () => {
    work = mkdtempSync(join(tmpdir(), 'moderato-api-'));
    cpSync(join(fixtures, 'openapi.json'), join(work, 'openapi.json'));
    vi.spyOn(console, 'log').mockImplementation(() => undefined);
    vi.spyOn(console, 'error').mockImplementation(() => undefined);
    const args = ['--cwd', work, '--input', 'openapi.json', '--output', 'src/api/generated'];
    expect(await main(['generate', ...args])).toBe(0);

    const paths = document.paths as Record<string, unknown>;
    const rest = Object.fromEntries(Object.entries(paths).filter(([path]) => path !== '/banking/accounts'));
    writeFileSync(join(work, 'openapi.json'), JSON.stringify({ ...document, paths: rest }));
    expect(await main(['check', ...args])).toBe(1);
  }, 60_000);

  it('prints usage without arguments', async () => {
    const error = vi.spyOn(console, 'error').mockImplementation(() => undefined);
    expect(await main([])).toBe(2);
    expect(error.mock.calls.flat().join('\n')).toContain('Usage');
  });
});
