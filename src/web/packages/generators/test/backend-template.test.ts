import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { featureTemplate } from '../src/index.js';

interface Parameter {
  name: string;
  in: string;
  schema: { maxLength?: number };
}

interface Fixture {
  paths: Record<string, { get: { operationId: string; parameters: Parameter[] } }>;
  components: { schemas: Record<string, { required: string[] }> };
}

// The operations as the host of a generated app documents them; `node scripts/template-smoke.mjs` compares and (--write-fixture) writes them.
const operationOf = (kind: 'query' | 'get') => {
  const fixture = JSON.parse(
    readFileSync(
      new URL(`./fixtures/moderato-feature-${kind}.openapi.json`, import.meta.url),
      'utf8',
    ),
  ) as Fixture;
  const [path, { get: operation }] = Object.entries(fixture.paths)[0]!;
  const name = operation.operationId.charAt(0).toLowerCase() + operation.operationId.slice(1);
  return { path, name, operation, schemas: fixture.components.schemas };
};

const { files } = featureTemplate({
  name: 'products',
  scope: '@acme',
  app: 'Acme',
  module: 'Catalog',
  moderatoVersion: '0.1.0',
});
const backend = files['test/app.tsx']!;
const listPage = files['src/pages/ProductsListPage/ProductsListPage.tsx']!;

describe('The list page against `dotnet new moderato-feature --kind query`', () => {
  const { path, name, operation, schemas } = operationOf('query');

  it('calls the operation with its parameters', () => {
    const state: Record<string, string> = { Search: 'q', Page: 'page', PageSize: 'pageSize' };
    const passed = operation.parameters.map((p) => `${p.name}: ${state[p.name]!}`).join(', ');
    expect(files['src/queries.ts']).toContain(`${name}Query({ ${passed} })`);
  });

  it('stops typing a search at the length the operation accepts', () => {
    const search = operation.parameters.find((p) => p.name === 'Search')!;
    expect(listPage).toContain(`maxLength={${String(search.schema.maxLength)}}`);
  });

  it('fakes the route and every property the response always has', () => {
    expect(backend).toContain(`url.pathname === '${path}'`);
    const fields = /Response\.json\(\{ (items.*?) \}\)/.exec(backend)![1]!;
    expect(fields.split(', ').map((field) => field.split(':')[0])).toEqual(
      schemas['PagedResultOfListProductsItem']!.required,
    );
    expect(listPage).toMatch(
      new RegExp(
        `interface Item \\{\\s*${schemas['ListProductsItem']!.required.map((p) => `${p}: string;`).join('\\s*')}\\s*\\}`,
      ),
    );
  });
});

describe('The detail page against `dotnet new moderato-feature --kind get`', () => {
  const { path, name, operation, schemas } = operationOf('get');

  it('calls the operation with the ID of the route, its only path parameter', () => {
    expect(operation.parameters.filter((p) => p.in === 'path')).toHaveLength(1);
    expect(files['src/queries.ts']).toContain(`export const getProduct = ${name}Query;`);
  });

  it('fakes the route and every property the response always has', () => {
    expect(backend).toContain(`url.pathname === \`${path.replace(/\{\w+\}/, '${id}')}\``);
    const item = /const items = \[\s*\{ (.*?) \}/.exec(backend)![1]!;
    expect(item.split(', ').map((field) => field.split(':')[0])).toEqual(
      schemas['GetProductResponse']!.required,
    );
  });
});
