import { describe, expect, it } from 'vitest';
import { existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { generateClient } from '@moderato-dev/api/node';
import { featureNames, featureTemplate, renderFeature, validateFeatureName, writeFeature } from '../src/index.js';

const options = { name: 'customer-notes', scope: '@acme', app: 'Acme', module: 'Notes', moderatoVersion: '0.1.0' };

describe('Feature names', () => {
  it('derive every spelling from kebab-case', () => {
    expect(featureNames('customer-notes')).toEqual({
      kebab: 'customer-notes',
      pascal: 'CustomerNotes',
      camel: 'customerNotes',
      title: 'Customer notes',
    });
  });

  it('drop a features- prefix', () => {
    expect(featureNames('features-accounts').kebab).toBe('accounts');
  });

  it.each(['Accounts', 'customer_notes', '-x', '1st', ''])('reject %j', (name) => {
    expect(validateFeatureName(name)).toMatch(/kebab-case/);
  });
});

describe('The feature template', () => {
  const template = featureTemplate(options);
  const pkg = JSON.parse(template.files['package.json']!) as {
    name: string;
    peerDependencies: Record<string, string>;
    devDependencies: Record<string, string>;
    scripts: Record<string, string>;
  };

  it('is a package of the app scope that uses the chosen framework version', () => {
    expect(template.directory).toBe('customer-notes');
    expect(pkg.name).toBe('@acme/features-customer-notes');
    expect(pkg.peerDependencies['@moderato-dev/shell']).toBe('0.1.0');
    expect(pkg.devDependencies['@moderato-dev/ui-tailwind']).toBe('0.1.0');
  });

  it('pins every tool version exactly', () => {
    for (const [name, version] of Object.entries(pkg.devDependencies)) {
      if (!name.startsWith('@moderato-dev/')) expect(version, name).toMatch(/^\d+\.\d+\.\d+$/);
    }
  });

  it('fails the build when generated code drifts from its sources', () => {
    expect(pkg.scripts['build']).toContain('moderato-api check');
    expect(pkg.scripts['build']).toContain('--output src/api/generated');
    expect(pkg.scripts['build']).toContain('moderato-i18n check');
  });

  it('generates from the host document filtered to its module (the tag is the module name, not the feature name)', () => {
    const host = '../../Acme.Host/openapi/Acme.Host.json';
    expect(pkg.scripts['generate']).toContain(`--input ${host} --tags Notes --output src/api/generated`);
    expect(pkg.scripts['build']).toContain(`moderato-api check --input ${host} --tags Notes`);
  });

  it('writes no placeholder OpenAPI document', () => {
    expect(Object.keys(template.files).filter((f) => f.startsWith('openapi/'))).toEqual([]);
  });

  it('exports one query scope named after the feature', () => {
    expect(template.files['src/api/index.ts']).toContain("queryScope('customer-notes')");
  });

  it('lints with the feature boundaries', () => {
    expect(template.files['eslint.config.js']).toContain("role: 'feature'");
  });

  it('has the same keys in every language', () => {
    const keys = (language: string) =>
      Object.keys(JSON.parse(template.files[`src/locales/${language}.json`]!) as object)
        .filter((k) => !k.startsWith('@'))
        .sort();
    const all = featureTemplate({ ...options, languages: ['en', 'nl', 'fr', 'de'] });
    const allKeys = (language: string) =>
      Object.keys(JSON.parse(all.files[`src/locales/${language}.json`]!) as object)
        .filter((k) => !k.startsWith('@'))
        .sort();
    for (const language of ['nl', 'fr', 'de']) expect(allKeys(language), language).toEqual(allKeys('en'));
    expect(keys('nl')).toEqual(keys('en'));
  });

  it('ships English and Dutch unless the app configures other languages', () => {
    expect(
      Object.keys(template.files)
        .filter((f) => f.startsWith('src/locales/'))
        .sort(),
    ).toEqual(['src/locales/en.json', 'src/locales/nl.json']);
    expect(template.files['src/i18n.ts']).not.toContain("'./locales/fr.json'");
    const french = featureTemplate({ ...options, languages: ['en', 'fr'] });
    expect(french.files['src/locales/fr.json']).toBeDefined();
    expect(french.files['src/i18n.ts']).toContain("fr: () => import('./locales/fr.json'");
  });

  it('starts a language without starter translations from the base language, to be translated', () => {
    const other = featureTemplate({ ...options, languages: ['en', 'pt-BR'] });
    expect(other.files['src/locales/pt-BR.json']).toBe(other.files['src/locales/en.json']);
    expect(other.files['src/i18n.ts']).toContain("'pt-BR': () => import('./locales/pt-BR.json'");
  });

  it('takes the first language as the base: its file is the source of the typed keys', () => {
    expect(featureTemplate({ ...options, languages: ['fr', 'en'] }).baseLocalePath).toBe('src/locales/fr.json');
  });

  it('can use the form helpers of the shell: @tanstack/react-form is a peer and dev dependency', () => {
    expect(pkg.peerDependencies['@tanstack/react-form']).toBeDefined();
    expect(pkg.devDependencies['@tanstack/react-form']).toMatch(/^\d+\.\d+\.\d+$/);
  });

  it('has a translatable navigation label', () => {
    expect(template.files['src/index.ts']).toContain("labelKey: 'title', namespace: 'customer-notes'");
  });

  it('polyfills what jsdom lacks and waits long enough for lazy routes in its test setup', () => {
    const setup = template.files['test/setup.ts']!;
    expect(setup).toContain('showModal');
    expect(setup).toContain('asyncUtilTimeout');
  });

  it('gives each page test file time for its first lazy route', () => {
    expect(template.files['vitest.config.ts']).toContain('testTimeout: 15_000');
  });

  it('loads its pages lazily and guards navigation with a permission', () => {
    expect(template.files['src/routes.ts']).toContain(
      "lazyRouteComponent(() => import('./pages/CustomerNotesListPage/CustomerNotesListPage.js'), 'CustomerNotesListPage')",
    );
    expect(template.files['src/index.ts']).toContain("permission: 'customer-notes.read'");
  });

  it('calls its module under /api/<module>/<feature>, as the host mounts it (ADR-0044)', () => {
    expect(template.starterOpenApi).toContain('"/api/notes/customer-notes"');
    expect(template.starterOpenApi).toContain('"operationId": "ListCustomerNotes"');
    expect(template.starterOpenApi).not.toContain('{id}');
    expect(template.files['src/pages/CustomerNotesListPage/CustomerNotesListPage.test.tsx']).toContain(
      "url.pathname === '/api/notes/customer-notes'",
    );
  });

  it('calls the list operation with the Page and PageSize the backend takes, and has no detail page', () => {
    expect(template.files['src/api/index.ts']).toContain('{ Page: page, PageSize: pageSize }');
    expect(template.files['src/api/index.ts']).not.toContain('search:');
    expect(template.files['src/pages/CustomerNotesListPage/CustomerNotesListPage.tsx']).toContain('totalPages ?? 0');
    expect(Object.keys(template.files).filter((f) => f.includes('DetailPage'))).toEqual([]);
    expect(template.files['src/routes.ts']).not.toContain('Detail');
  });

  it('keeps UI plumbing out: pages use contract components only', () => {
    const page = template.files['src/pages/CustomerNotesListPage/CustomerNotesListPage.tsx']!;
    expect(page).toContain("from '@moderato-dev/ui-contracts'");
    expect(page).not.toMatch(/className=|<div|<table/);
  });
});

describe('Rendering a feature', () => {
  it('adds the generated API and message types, so it builds at once', async () => {
    const feature = await renderFeature(options);
    expect(feature.files['src/api/generated/index.ts']).toContain("export * from './notes/notes.js'");
    expect(feature.files['src/api/generated/index.ts']).toMatch(/^\/\/ moderato-api:starter/);
    expect(feature.files['.gitattributes']).toContain('linguist-generated');
    expect(feature.files['src/api/generated/notes/notes.ts']).toContain('export const listCustomerNotes = async (');
    expect(feature.files['src/locales/messages.gen.ts']).toContain("'customer-notes': CustomerNotesMessages");
  });

  const hostDocument = {
    openapi: '3.2.0',
    info: { title: 'Host', version: '1' },
    paths: {
      '/api/notes': {
        get: {
          operationId: 'ListHostNotes',
          tags: ['Notes'],
          responses: { '200': { description: 'OK', content: { 'application/json': { schema: { type: 'string' } } } } },
        },
      },
    },
  };

  it('generates from the host document when it already holds the module, so the committed client matches `generate`', async () => {
    const feature = await renderFeature(options, hostDocument);
    const expected = await generateClient(hostDocument, { tags: ['Notes'] });
    const generated = Object.fromEntries(
      Object.entries(feature.files).filter(([path]) => path.startsWith('src/api/generated/')),
    );
    expect(generated).toEqual(
      Object.fromEntries(Object.entries(expected).map(([path, content]) => [`src/api/generated/${path}`, content])),
    );
    expect(feature.files['src/api/generated/notes/notes.ts']).toContain('listHostNotes');
  });

  it('starts from a client equal to the one generated from the operation `dotnet new moderato-feature --kind query` emits', async () => {
    const item = 'CustomerNotesItem';
    const ref = (name: string) => ({ $ref: `#/components/schemas/${name}` });
    const int = (format: string) => ({ type: 'integer', format });
    const backendDocument = {
      openapi: '3.2.0',
      info: {
        title: 'Customer notes API',
        version: '1.0.0',
        description: "Stand-in for the module's operations in the host document.",
      },
      paths: {
        '/api/notes/customer-notes': {
          get: {
            operationId: 'ListCustomerNotes',
            tags: ['Notes'],
            parameters: [
              { name: 'Page', in: 'query', schema: { ...int('int32'), default: 1 } },
              { name: 'PageSize', in: 'query', schema: { ...int('int32'), default: 25 } },
            ],
            responses: {
              '200': { description: 'OK', content: { 'application/json': { schema: ref(`PagedResultOf${item}`) } } },
              '400': {
                description: 'Bad Request',
                content: { 'application/problem+json': { schema: ref('HttpValidationProblemDetails') } },
              },
            },
          },
        },
      },
      components: {
        schemas: {
          [item]: {
            type: 'object',
            required: ['id', 'name'],
            properties: { id: { type: 'string', format: 'uuid' }, name: { type: 'string' } },
          },
          [`PagedResultOf${item}`]: {
            type: 'object',
            required: ['items', 'page', 'pageSize', 'totalItems'],
            properties: {
              items: { type: 'array', items: ref(item) },
              page: int('int32'),
              pageSize: int('int32'),
              totalItems: int('int64'),
              totalPages: { ...int('int32'), readOnly: true },
            },
          },
          HttpValidationProblemDetails: {
            type: 'object',
            properties: {
              type: { type: ['string', 'null'] },
              title: { type: ['string', 'null'] },
              status: { type: ['integer', 'null'], format: 'int32' },
              detail: { type: ['string', 'null'] },
              errors: { type: 'object', additionalProperties: { type: 'array', items: { type: 'string' } } },
            },
          },
        },
      },
    };
    const starter = await renderFeature(options);
    const expected = await generateClient(backendDocument, { tags: ['Notes'] });
    for (const [path, content] of Object.entries(expected)) {
      if (path === 'index.ts') continue;
      expect(starter.files[`src/api/generated/${path}`], path).toBe(content);
    }
  });

  it('keeps the starter when the host document lacks the module', async () => {
    const other = { ...hostDocument, paths: {} };
    const feature = await renderFeature(options, other);
    expect(feature.files['src/api/generated/index.ts']).toMatch(/^\/\/ moderato-api:starter/);
  });

  it('writeFeature reads the host document from the path the feature generates from', async () => {
    const app = mkdtempSync(join(tmpdir(), 'moderato-feature-'));
    try {
      mkdirSync(join(app, 'src', 'Acme.Host', 'openapi'), { recursive: true });
      writeFileSync(join(app, 'src', 'Acme.Host', 'openapi', 'Acme.Host.json'), JSON.stringify(hostDocument));
      const root = await writeFeature(join(app, 'src', 'web-features'), options, existsSync);
      expect(readFileSync(join(root, 'src/api/generated/notes/notes.ts'), 'utf8')).toContain('listHostNotes');
    } finally {
      rmSync(app, { recursive: true, force: true });
    }
  });

  it('names the host document and says to rebuild the host when it cannot be read', async () => {
    const app = mkdtempSync(join(tmpdir(), 'moderato-feature-'));
    try {
      mkdirSync(join(app, 'src', 'Acme.Host', 'openapi'), { recursive: true });
      writeFileSync(join(app, 'src', 'Acme.Host', 'openapi', 'Acme.Host.json'), '{ "paths": ');
      await expect(writeFeature(join(app, 'src', 'web-features'), options, existsSync)).rejects.toThrow(
        /Acme\.Host\.json.*rebuild the host/s,
      );
    } finally {
      rmSync(app, { recursive: true, force: true });
    }
  });
});
