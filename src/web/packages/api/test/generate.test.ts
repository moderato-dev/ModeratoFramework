// @vitest-environment node
import {
  cpSync,
  existsSync,
  mkdirSync,
  mkdtempSync,
  readFileSync,
  rmSync,
  writeFileSync,
} from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import ts from 'typescript';
import { afterEach, beforeAll, describe, expect, it, vi } from 'vitest';
import {
  filterByTags,
  generateClient,
  writeClient,
  type GeneratedFiles,
} from '../src/node/index.js';
import { main } from '../src/node/cli.js';

const fixtures = fileURLToPath(new URL('./fixtures/', import.meta.url));
const document = JSON.parse(readFileSync(join(fixtures, 'openapi.json'), 'utf8')) as Record<
  string,
  unknown
>;

describe('generating the client from an OpenAPI 3.2 document', () => {
  let files: GeneratedFiles = {};
  beforeAll(async () => {
    files = await generateClient({ banking: document });
  }, 60_000);

  it('generates one function per operationId', () => {
    const banking = files['banking/banking.ts'] ?? '';
    for (const name of [
      'listAccounts',
      'getAccount',
      'renameAccount',
      'openAccount',
      'eligibleCustomersForAccount',
    ]) {
      expect(banking).toContain(`export const ${name} = async (`);
    }
  });

  it('names the folder as the document, whatever the tag of its operations', async () => {
    const get = {
      operationId: 'getThing',
      tags: ['OAuth2Clients'],
      responses: { 204: { description: '' } },
    };
    const client = await generateClient({
      'o-auth-2-clients': { ...document, paths: { '/thing': { get } } },
    });
    expect(client['o-auth-2-clients/index.ts']).toContain("export * from './o-auth-2-clients.js'");
  });

  it('generates a QUERY operation with method QUERY and a body', () => {
    const banking = files['banking/banking.ts'] ?? '';
    expect(banking).toMatch(
      /eligibleCustomersForAccount = async \(eligibleCustomersQuery: EligibleCustomersQuery,/,
    );
    expect(banking).toContain("jsonRequestOptions('QUERY', eligibleCustomersQuery");
  });

  it('writes the two-line fetch module the generated code imports, the shell instance by default', () => {
    expect(files['fetch.ts']).toBe("export { appFetch as apiFetch } from '@moderato-dev/shell';\n");
    expect(files['banking/banking.ts']).toMatch(/import \{ apiFetch \} from '\.\.\/fetch\.js'/);
  });

  it('is deterministic', async () => {
    expect(await generateClient({ banking: document })).toEqual(files);
  });
});

describe('one client per app: a folder per module, each from its own document (#284, #85)', () => {
  const customerNotes = {
    ...document,
    components: {
      schemas: {
        AccountResponse: { type: 'object', properties: { note: { type: 'string' } } },
      },
    },
    paths: {
      '/customer-notes/{noteId}': {
        get: {
          operationId: 'GetNote',
          tags: ['CustomerNotes'],
          parameters: [{ name: 'noteId', in: 'path', required: true, schema: { type: 'string' } }],
          responses: {
            '200': {
              description: 'ok',
              content: {
                'application/json': { schema: { $ref: '#/components/schemas/AccountResponse' } },
              },
            },
          },
        },
        delete: {
          operationId: 'RemoveNote',
          tags: ['CustomerNotes'],
          parameters: [{ name: 'noteId', in: 'path', required: true, schema: { type: 'string' } }],
          responses: { '204': { description: 'gone' } },
        },
      },
    },
  };
  let files: GeneratedFiles = {};
  beforeAll(async () => {
    files = await generateClient({ banking: document, 'customer-notes': customerNotes });
  }, 60_000);

  it('writes a folder per module: its functions, its query and mutation options and an index', () => {
    for (const module of ['banking', 'customer-notes']) {
      for (const file of [`${module}.ts`, 'queries.ts', 'index.ts']) {
        expect(files[`${module}/${file}`]).toBeDefined();
      }
    }
    expect(files['customer-notes/index.ts']).toBe(
      "export * from './customer-notes.js';\nexport * from './queries.js';\nexport * from './model/index.js';\n",
    );
  });

  it('gives each module its own model, so two modules may use one name', () => {
    expect(files['banking/model/accountResponse.ts']).not.toContain('note');
    expect(files['customer-notes/model/accountResponse.ts']).toContain('note?: string');
    expect(Object.keys(files).filter((path) => path.startsWith('model/'))).toEqual([]);
  });

  it('emits query options per GET and QUERY operation, keyed in one scope per module', () => {
    const queries = files['banking/queries.ts'] ?? '';
    expect(queries).toContain("export const bankingQueries = queryScope('banking');");
    expect(queries).toContain(
      "export const getAccountQuery = (accountId: string) =>\n  bankingQueries.queryOptions('getAccount', (init) => getAccount(accountId, init), [accountId]);",
    );
    expect(queries).toContain('export const listAccountsQuery = (params?: ListAccountsParams) =>');
    expect(queries).toContain(
      'export const eligibleCustomersForAccountQuery = (eligibleCustomersQuery: EligibleCustomersQuery) =>',
    );
    expect(files['customer-notes/queries.ts']).toContain(
      "export const customerNotesQueries = queryScope('customer-notes');",
    );
  });

  it('emits mutation options: path parameters bound when the hook is made, the body as the variables', () => {
    expect(files['banking/queries.ts']).toContain(
      "export const renameAccountMutation = (accountId: string, request?: ApiRequestInit) =>\n  bankingQueries.mutationOptions('renameAccount', (renameAccountRequest: RenameAccountRequest, init) =>\n    renameAccount(accountId, renameAccountRequest, { ...request, ...init }),\n  );",
    );
    expect(files['customer-notes/queries.ts']).toContain(
      "customerNotesQueries.mutationOptions('removeNote', (_: ApiNoBody, init) =>\n    removeNote(noteId, { ...request, ...init }),",
    );
  });

  it('compiles under NodeNext with the strict library settings', () => {
    const root = fileURLToPath(new URL('../', import.meta.url));
    const work = mkdtempSync(join(root, '.tmp-'));
    try {
      const all: GeneratedFiles = {
        ...files,
        'fetch.ts':
          "import type { ApiRequestInit } from '@moderato-dev/api';\nexport const apiFetch = <T>(url: string, init?: ApiRequestInit): Promise<T> => Promise.resolve([url, init] as T);\n",
      };
      writeClient(join(work, 'src'), all);
      const program = ts.createProgram(
        Object.keys(all).map((p) => join(work, 'src', p)),
        {
          strict: true,
          noUnusedLocals: true,
          noUnusedParameters: true,
          noUncheckedIndexedAccess: true,
          verbatimModuleSyntax: true,
          noEmit: true,
          skipLibCheck: true,
          lib: ['lib.es2023.d.ts', 'lib.dom.d.ts'],
          target: ts.ScriptTarget.ES2022,
          module: ts.ModuleKind.NodeNext,
          moduleResolution: ts.ModuleResolutionKind.NodeNext,
          paths: { '@moderato-dev/api': [join(root, 'src/index.ts')] },
        },
      );
      const errors = ts
        .getPreEmitDiagnostics(program)
        .map(
          (d) =>
            `${d.file?.fileName ?? ''}: ${ts.flattenDiagnosticMessageText(d.messageText, '\n')}`,
        );
      expect(errors).toEqual([]);
    } finally {
      rmSync(work, { recursive: true, force: true });
    }
  }, 60_000);
});

describe('an app without modules yet (#202)', () => {
  it('generates only the fetch module without module documents', async () => {
    expect(Object.keys(await generateClient({}))).toEqual(['fetch.ts']);
  });

  it('writes nothing for a module without operations', async () => {
    const empty = {
      openapi: '3.2.0',
      info: { title: 'Probe.Host | v1', version: '1.0.0' },
      paths: {},
    };
    const files = await generateClient({ probe: empty });
    expect(Object.keys(files)).toEqual(['fetch.ts']);
  }, 60_000);

  it('leaves the empty model index of a module without models out of its index', async () => {
    const get = { operationId: 'Ping', responses: { 204: { description: '' } } };
    const files = await generateClient({
      probe: { openapi: '3.2.0', info: document.info, paths: { '/ping': { get } } },
    });
    expect(files['probe/index.ts']).toBe(
      "export * from './probe.js';\nexport * from './queries.js';\n",
    );
  }, 60_000);
});

describe('every relative import of the generated client names its .js file (NodeNext)', () => {
  it('holds for the fixture document', async () => {
    const files = await generateClient({ banking: document });
    const imports = Object.values(files).flatMap((content) =>
      [...content.matchAll(/from '(\.\.?\/[^']*)'/g)].map((m) => m[1]),
    );
    expect(imports.length).toBeGreaterThan(0);
    expect(imports.filter((specifier) => !specifier?.endsWith('.js'))).toEqual([]);
  }, 60_000);
});

describe('the generated functions call apiFetch with the request init', () => {
  it('passes signal and idempotencyKey through, adding method and body', async () => {
    const files = await generateClient({ banking: document });
    const asModule = (code: string) =>
      `data:text/javascript;base64,${Buffer.from(code).toString('base64')}`;
    const probe = asModule(
      'export const apiFetch = (url, init) => { (globalThis.__calls ??= []).push([url, init]); return Promise.resolve(undefined); };',
    );
    const js = ts
      .transpileModule(files['banking/banking.ts'] ?? '', {
        compilerOptions: { target: ts.ScriptTarget.ES2022 },
      })
      .outputText.replace(/'\.\.\/fetch\.js'/, `'${probe}'`);
    const generated = (await import(/* @vite-ignore */ asModule(js))) as Record<
      string,
      (...args: unknown[]) => Promise<unknown>
    >;
    const calls: [string, RequestInit & { idempotencyKey?: string }][] = [];
    (globalThis as { __calls?: typeof calls }).__calls = calls;
    const controller = new AbortController();
    await generated.renameAccount!(
      'a1',
      { name: 'x' },
      { signal: controller.signal, idempotencyKey: 'k1' },
    );
    const [url, init] = calls[0]!;
    expect(url).toBe('/banking/accounts/a1');
    expect(init.signal).toBe(controller.signal);
    expect(init.idempotencyKey).toBe('k1');
    expect(init.method).toBe('PUT');
    expect(init.body).toBe('{"name":"x"}');
  });
});

describe('filtering the document by module tag', () => {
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
          Derived: {
            type: 'object',
            properties: { x: { $ref: '#/components/schemas/Odd%20Name' } },
          },
          'Odd Name': { type: 'object' },
          Other: { type: 'object' },
        },
      },
    };
    const kept = (filterByTags(doc, ['M']).components as { schemas: object }).schemas;
    expect(Object.keys(kept).sort()).toEqual(['Base', 'Derived', 'Odd Name']);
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
                content: {
                  'application/json': { schema: { $ref: '#/components/schemas/Foo/properties/x' } },
                },
              },
            },
          },
        },
      },
      components: {
        schemas: {
          Foo: { type: 'object', properties: { x: { type: 'string' } } },
          Other: { type: 'object' },
        },
      },
    };
    const kept = (filterByTags(doc, ['M']).components as { schemas: object }).schemas;
    expect(Object.keys(kept)).toEqual(['Foo']);
  });
});

describe('path parameters', () => {
  it('a path parameter is URL-encoded', async () => {
    const files = await generateClient({ banking: document });
    const asModule = (code: string) =>
      `data:text/javascript;base64,${Buffer.from(code).toString('base64')}`;
    const probe = asModule(
      'export const apiFetch = (url, init) => { (globalThis.__urls ??= []).push(url); return Promise.resolve(undefined); };',
    );
    const js = ts
      .transpileModule(files['banking/banking.ts'] ?? '', {
        compilerOptions: { target: ts.ScriptTarget.ES2022 },
      })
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
    if (work) {
      rmSync(work, { recursive: true, force: true });
    }
    vi.restoreAllMocks();
  });

  it('generate writes the folder and .gitattributes; check passes until the document changes', async () => {
    work = mkdtempSync(join(tmpdir(), 'moderato-api-'));
    mkdirSync(join(work, 'openapi'));
    cpSync(join(fixtures, 'openapi.json'), join(work, 'openapi/banking.json'));
    writeFileSync(join(work, 'openapi/Acme.Host.json'), '{}');
    vi.spyOn(console, 'log').mockImplementation(() => undefined);
    vi.spyOn(console, 'error').mockImplementation(() => undefined);
    const args = ['--cwd', work, '--input', 'openapi', '--output', 'src/api/generated'];

    expect(await main(['check', ...args])).toBe(1);
    expect(await main(['generate', ...args])).toBe(0);
    expect(existsSync(join(work, 'src/api/generated/banking/banking.ts'))).toBe(true);
    expect(readFileSync(join(work, '.gitattributes'), 'utf8')).toBe(
      'src/api/generated/** linguist-generated\n',
    );
    expect(await main(['generate', ...args])).toBe(0);
    expect(readFileSync(join(work, '.gitattributes'), 'utf8')).toBe(
      'src/api/generated/** linguist-generated\n',
    );
    expect(await main(['check', ...args])).toBe(0);
  }, 60_000);

  it('check fails when the document changes', async () => {
    work = mkdtempSync(join(tmpdir(), 'moderato-api-'));
    mkdirSync(join(work, 'openapi'));
    cpSync(join(fixtures, 'openapi.json'), join(work, 'openapi/banking.json'));
    writeFileSync(join(work, 'openapi/Acme.Host.json'), '{}');
    vi.spyOn(console, 'log').mockImplementation(() => undefined);
    vi.spyOn(console, 'error').mockImplementation(() => undefined);
    const args = ['--cwd', work, '--input', 'openapi', '--output', 'src/api/generated'];
    expect(await main(['generate', ...args])).toBe(0);

    const paths = document.paths as Record<string, unknown>;
    const rest = Object.fromEntries(
      Object.entries(paths).filter(([path]) => path !== '/banking/accounts'),
    );
    writeFileSync(join(work, 'openapi/banking.json'), JSON.stringify({ ...document, paths: rest }));
    expect(await main(['check', ...args])).toBe(1);
  }, 60_000);

  it.each([
    ['the combined document', 'Acme.Host.json', /Pass the openapi folder/],
    ['a folder without documents', '', /Run dotnet build first/],
  ])('refuses %s with the remedy', async (_, input, remedy) => {
    work = mkdtempSync(join(tmpdir(), 'moderato-api-'));
    if (input !== '') {
      writeFileSync(join(work, input), '{}');
    }
    const error = vi.spyOn(console, 'error').mockImplementation(() => undefined);
    expect(await main(['generate', '--input', join(work, input), '--output', 'src'])).toBe(1);
    expect(error.mock.calls.flat().join('\n')).toMatch(remedy);
  });

  it('prints usage without arguments', async () => {
    const error = vi.spyOn(console, 'error').mockImplementation(() => undefined);
    expect(await main([])).toBe(2);
    expect(error.mock.calls.flat().join('\n')).toContain('Usage');
  });
});
