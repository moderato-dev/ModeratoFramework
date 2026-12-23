import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { featureTemplate } from '../src/index.js';

describe('The list page against `dotnet new moderato-feature --kind query`', () => {
  // The operation as the host of a generated app documents it; `node scripts/template-smoke.mjs` compares and (--write-fixture) writes it.
  const fixture = JSON.parse(
    readFileSync(
      new URL('./fixtures/moderato-feature-query.openapi.json', import.meta.url),
      'utf8',
    ),
  ) as {
    paths: Record<string, { get: { operationId: string; parameters: { name: string }[] } }>;
    components: { schemas: Record<string, { required: string[] }> };
  };
  const [path, { get: operation }] = Object.entries(fixture.paths)[0]!;
  const { files } = featureTemplate({
    name: 'products',
    scope: '@acme',
    app: 'Acme',
    module: 'Catalog',
    moderatoVersion: '0.1.0',
  });
  const test = files['src/pages/ProductsListPage/ProductsListPage.test.tsx']!;

  it('calls the operation with its parameters', () => {
    const name = operation.operationId.charAt(0).toLowerCase() + operation.operationId.slice(1);
    const passed = operation.parameters
      .map((p) => `${p.name}: ${p.name.charAt(0).toLowerCase()}${p.name.slice(1)}`)
      .join(', ');
    expect(files['src/queries.ts']).toContain(`${name}Query({ ${passed} })`);
  });

  it('fakes the route and every property the response always has', () => {
    expect(test).toContain(`url.pathname === '${path}'`);
    const fields = /Response\.json\(\{ (items.*?) \}\)/.exec(test)![1]!;
    expect(fields.split(', ').map((field) => field.split(':')[0])).toEqual(
      fixture.components.schemas['PagedResultOfListProductsItem']!.required,
    );
    expect(files['src/pages/ProductsListPage/ProductsListPage.tsx']).toMatch(
      new RegExp(
        `interface Item \\{\\s*${fixture.components.schemas['ListProductsItem']!.required.map((p) => `${p}: string;`).join('\\s*')}\\s*\\}`,
      ),
    );
  });
});
