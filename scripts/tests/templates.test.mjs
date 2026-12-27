import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { existsSync, readdirSync, readFileSync } from 'node:fs';
import { wireFeatureIntoModule, wireFeatureIntoWebApp, addTranslation, addHttpClientSetting, kebab, operationOf } from '../lib/templates.mjs';

describe('wireFeatureIntoModule', () => {
  const files = {
    module: 'class M\n        // Handlers: one AddScoped per use case.\n        // Endpoints: one Map per use case, e.g. app.Map<X>();\n}',
    permissions: 'public static IReadOnlyList<string> All { get; } = [];',
  };
  test('registers handler and endpoint and lists the permission', () => {
    const wired = wireFeatureIntoModule({ module: 'Catalog', area: 'Products', feature: 'AddProduct' }, files);
    assert.match(wired.module, /Handlers: one AddScoped per use case\.\n        services.AddScoped<AddProductHandler>\(\);/);
    assert.match(wired.module, /app.Map<AddProductEndpoint>\(\);/);
    assert.match(wired.module, /^using Catalog.Api.Products;\nusing Catalog.Application.Products;\n/);
    assert.match(wired.permissions, /All \{ get; \} =\n        \[\n            AddProductPermissions.Required\n        \];/);
  });
  test('lists one permission per line, so a long list stays under the line limit (MOD0903)', () => {
    const first = wireFeatureIntoModule({ module: 'Catalog', area: 'Products', feature: 'AddProduct' }, files);
    const second = wireFeatureIntoModule({ module: 'Catalog', area: 'Products', feature: 'ListProducts' }, { ...files, ...first });
    assert.match(second.permissions, /\[\n            AddProductPermissions.Required,\n            ListProductsPermissions.Required\n        \];/);
  });
  test('accepts the template shape, an empty list over two lines', () => {
    const permissions = 'public static IReadOnlyList<string> All { get; } =\n        [\n        ];';
    const wired = wireFeatureIntoModule({ module: 'Catalog', area: 'Products', feature: 'AddProduct' }, { ...files, permissions });
    assert.match(wired.permissions, /=\n        \[\n            AddProductPermissions.Required\n        \];/);
  });
  test('an anonymous use case (--allow-anonymous) registers handler and endpoint and leaves the permissions alone', () => {
    const wired = wireFeatureIntoModule({ module: 'Catalog', area: 'Products', feature: 'ListProducts', allowAnonymous: true }, files);
    assert.match(wired.module, /app.Map<ListProductsEndpoint>\(\);/);
    assert.equal(wired.permissions, files.permissions);
  });
});

test('addTranslation keeps existing keys', () =>
  assert.deepEqual(JSON.parse(addTranslation('{"a":"1"}', 'b', '2')), { a: '1', b: '2' }));

test('addHttpClientSetting adds the client under Moderato:Http:Clients', () =>
  assert.equal(JSON.parse(addHttpClientSetting('{"Moderato":{}}', 'sanctions', 'https://x/')).Moderato.Http.Clients.sanctions.BaseAddress, 'https://x/'));

test('kebab matches the templates kebabCase form', () => {
  for (const [pascal, expected] of [['OrderItems', 'order-items'], ['HRModule', 'hr-module'], ['CRM', 'crm'], ['OAuth2Clients', 'o-auth-2-clients']])
    assert.equal(kebab(pascal), expected);
});

test('a second use case of the same area does not repeat the usings', () => {
  const files = { module: '// Handlers: one AddScoped per use case.\n// Endpoints: one Map per use case.\n', permissions: 'All { get; } = [];' };
  const first = wireFeatureIntoModule({ module: 'Catalog', area: 'Products', feature: 'AddProduct' }, files);
  const second = wireFeatureIntoModule({ module: 'Catalog', area: 'Products', feature: 'ListProducts' }, first);
  assert.equal(second.permissions.match(/using Catalog.Application.Contracts.Products;/g).length, 1);
  assert.equal(second.module.match(/using Catalog.Api.Products;/g).length, 1);
  assert.equal(second.module.match(/using Catalog.Application.Products;/g).length, 1);
});

describe('wireFeatureIntoWebApp', () => {
  const files = {
    packageJson: '{"name":"@app/web","dependencies":{"react":"1"}}',
    features: "import { homeFeature } from './home.js';\n// features:import\n\nexport const features = [\n  homeFeature,\n  // features:list\n] as const;\nexport const featureMessages: Namespace[] = [\n  // features:messages\n];\n",
  };
  test('adds the package, the import, the feature and its messages', () => {
    const wired = wireFeatureIntoWebApp({ scope: '@app', feature: 'customer-notes' }, files);
    assert.equal(JSON.parse(wired.packageJson).dependencies['@app/features-customer-notes'], 'workspace:*');
    assert.match(wired.features, /import \{ customerNotesFeature, customerNotesMessages \} from '@app\/features-customer-notes';\n\/\/ features:import/);
    assert.match(wired.features, /homeFeature,\n  customerNotesFeature,\n  \/\/ features:list/);
    assert.match(wired.features, /customerNotesMessages,\n  \/\/ features:messages/);
  });
  test('a second feature is added after the first', () => {
    const first = wireFeatureIntoWebApp({ scope: '@app', feature: 'orders' }, files);
    const second = wireFeatureIntoWebApp({ scope: '@app', feature: 'customers' }, { ...files, ...first });
    assert.match(second.features, /ordersFeature,\n  customersFeature,\n  \/\/ features:list/);
  });
  test('fails when the markers are gone', () =>
    assert.throws(() => wireFeatureIntoWebApp({ scope: '@app', feature: 'x' }, { ...files, features: 'nothing' }), /not found/));
});

describe('the template .npmrc', () => {
  test('maps the owner scope @moderato-dev to GitHub Packages (it accepts only the owner scope)', () => {
    for (const file of ['templates/app/.npmrc', 'templates/project/.npmrc'])
      assert.match(readFileSync(new URL('../../' + file, import.meta.url), 'utf8'), /^@moderato-dev:registry=https:\/\/npm\.pkg\.github\.com$/m);
  });
});

describe('moderato-app --auth (ADR-0036)', () => {
  const template = JSON.parse(readFileSync(new URL('../../templates/app/.template.config/template.json', import.meta.url), 'utf8'));
  const host = JSON.parse(readFileSync(new URL('../../templates/app/.template.config/dotnetcli.host.json', import.meta.url), 'utf8'));
  test('is a required choice without a default, of fake, oidc, windows, local and none', () => {
    const auth = template.symbols.auth;
    assert.equal(auth.datatype, 'choice');
    assert.equal(auth.isRequired, true);
    assert.equal(auth.defaultValue, undefined);
    assert.deepEqual(auth.choices.map((c) => c.choice), ['fake', 'oidc', 'windows', 'local', 'none']);
    assert.equal(host.symbolInfo.auth.longName, 'auth');
  });
  test('none generates no fake provider; no choice generates a start-up guard', () => {
    const modifiers = template.sources[0].modifiers;
    assert.ok(modifiers.some((m) => m.condition === '(authNone)' && m.exclude.includes('tools/FakeOidc/**') && m.exclude.includes('personas.json')));
    assert.ok(!modifiers.some((m) => m.exclude?.includes('src/ModeratoApp.Host/SignInSchemeGuard.cs')), 'local sign-in is built (#161): no start-up guard');
  });
});

describe('the Playwright scaffold of the app template (#58)', () => {
  const file = (path) => readFileSync(new URL(`../../templates/app/${path}`, import.meta.url), 'utf8');
  const sample = (path) => readFileSync(new URL(`../../samples/Ticketing/${path}`, import.meta.url), 'utf8');

  test('the home flow carries the tag of the area the template lists', () => {
    const areas = JSON.parse(file('src/web/e2e/areas.json'));
    assert.deepEqual(Object.keys(areas.areas), ['@app', '@browser']);
    assert.match(file('src/web/e2e/tests/home/home.spec.ts'), /tag: '@app'/);
  });

  test('the E2E package runs its flows with the script e2e, not test, so pnpm test needs no running stack', () => {
    const { scripts } = JSON.parse(file('src/web/e2e/package.json'));
    assert.equal(scripts.e2e, 'playwright test');
    assert.equal(scripts.test, undefined);
  });

  test('Playwright is pinned to the version the Ticketing harness uses', () => {
    const version = (text) => JSON.parse(text).devDependencies['@playwright/test'];
    assert.equal(version(file('src/web/e2e/package.json')), version(sample('src/web/e2e/package.json')));
  });

  test('the run script knows no Ticketing names and no payment provider', () => {
    const run = file('scripts/e2e/run.mjs');
    assert.doesNotMatch(run, /icketing|Psp/);
    assert.match(run, /ModeratoApp\.Host/);
  });

  test('the fake identity provider is started only when the app generated it (not with --auth none)', () => {
    const run = file('scripts/e2e/run.mjs');
    assert.match(run, /hasFakeOidc = existsSync/);
    assert.match(run, /if \(hasFakeOidc\) start\('fake-oidc'/);
  });

  test('the pull request gates start the host of E2E-full, whose flows run only in the nightly (#210)', () => {
    const repo = (path) => readFileSync(new URL(`../../${path}`, import.meta.url), 'utf8');
    assert.match(repo('.github/workflows/e2e-fast.yml'), /run: node scripts\/e2e\/run\.mjs --check-host/);
    assert.match(repo('scripts/template-smoke.mjs'), /'run\.mjs'\), '--check-host'/);
  });

  test('the Ticketing harness and the template share the affected-tags logic', () =>
    assert.equal(file('scripts/e2e/affected-tags.mjs'), sample('scripts/e2e/affected-tags.mjs')));
});

describe('moderato-app --tenants (#197)', () => {
  const { symbols } = JSON.parse(readFileSync(new URL('../../templates/app/.template.config/template.json', import.meta.url), 'utf8'));
  const apply = (symbol, value) => symbols[symbol].parameters.steps.reduce((text, { regex, replacement }) => text.replace(new RegExp(regex, 'g'), replacement), value);
  const generated = (symbol, value) => JSON.parse(`[${apply(symbol, apply('tenantsWithIds', value))}]`);
  test('each tenant gets its own GUID next to its slug, the same in the settings and the personas', () => {
    const slugs = Array.from({ length: 10 }, (_, index) => `tenant-${index}`);
    const tenants = generated('tenantsJson', slugs.join(','));
    assert.deepEqual(tenants.map((tenant) => tenant.Slug), slugs);
    assert.equal(new Set(tenants.map((tenant) => tenant.Id)).size, 10);
    for (const { Id } of tenants) assert.match(Id, /^[0-9a-f]{8}-[0-9a-f]{4}-7[0-9a-f]{3}-8[0-9a-f]{3}-[0-9a-f]{12}$/);
    const personas = generated('personasJson', slugs.join(','));
    for (const { Id, Slug } of tenants) assert.equal(personas.filter((persona) => persona.tenant === Slug && persona.tenantId === Id).length, 2);
  });
  test('plain dotnet new trims the entries: spaces around a comma are not part of a slug', () => {
    for (const value of ['acme,globex', 'acme, globex', '  acme ,\tglobex ']) {
      assert.deepEqual(generated('tenantsJson', value).map((tenant) => tenant.Slug), ['acme', 'globex'], value);
      assert.deepEqual(generated('personasJson', value).map((persona) => persona.id), ['acme-admin', 'acme-viewer', 'globex-admin', 'globex-viewer'], value);
    }
  });
  test('a space inside a slug is kept, so the start-up validation of the host names it', () =>
    assert.deepEqual(generated('tenantsJson', 'acme corp').map((tenant) => tenant.Slug), ['acme corp']));
});

describe('moderato-app --tenant-catalog and --user-scope (#273)', () => {
  const { symbols } = JSON.parse(readFileSync(new URL('../../templates/app/.template.config/template.json', import.meta.url), 'utf8'));
  test('are required without a default, unless --single-tenant', () => {
    for (const symbol of [symbols.tenantCatalog, symbols.userScope]) {
      assert.equal(symbol.isRequired, '(!singleTenant)');
      assert.equal(symbol.defaultValue, undefined);
    }
  });
  test('the seed creates the tenants with the ids of the personas', () => {
    const apply = (symbol, value) => symbols[symbol].parameters.steps.reduce((text, { regex, replacement }) => text.replace(new RegExp(regex, 'g'), replacement), value);
    const named = apply('tenantsWithIds', 'acme, globex');
    const seeded = [...apply('tenantsCode', named).matchAll(/Tenant\("([^"]+)", "([^"]+)"\)/g)].map(([, id, slug]) => `${id} ${slug}`);
    const personas = JSON.parse(`[${apply('personasJson', named)}]`).map((persona) => `${persona.tenantId} ${persona.tenant}`);
    assert.deepEqual(seeded, [...new Set(personas)]);
  });
});

describe('moderato-app --mcp (#310)', () => {
  const { symbols, sources } = JSON.parse(readFileSync(new URL('../../templates/app/.template.config/template.json', import.meta.url), 'utf8'));
  test('is off unless chosen (ADR-0063)', () => {
    assert.equal(symbols.mcp.defaultValue, 'false');
    assert.ok(sources[0].modifiers.some(({ condition, exclude }) =>
      condition === '(!aiClients)' && exclude.includes('tests/ModeratoApp.ConventionTests/ListingTheToolsForAiClients.cs')));
  });
  test('needs the app users, as the authorization server does', () => {
    const users = symbols.appUsers.value.replace(/^\(|\)$/g, '');
    assert.equal(symbols.aiClients.value, `(mcp && ${users})`);
  });
});

describe('moderato-app --tenant-resolvers (ADR-0064)', () => {
  const { symbols } = JSON.parse(readFileSync(new URL('../../templates/app/.template.config/template.json', import.meta.url), 'utf8'));
  const chosen = (value) =>
    Object.keys(symbols).filter((symbol) => symbols[symbol].generator === 'regexMatch' && new RegExp(symbols[symbol].parameters.pattern).test(value));
  test('is required without a default, unless --single-tenant', () => {
    assert.equal(symbols.tenantResolvers.isRequired, '(!singleTenant)');
    assert.equal(symbols.tenantResolvers.defaultValue, undefined);
  });
  test('each name in the list switches on its line in Setup/Platform.cs', () => {
    const platform = readFileSync(new URL('../../templates/app/src/ModeratoApp.Host/Setup/Platform.cs', import.meta.url), 'utf8');
    assert.deepEqual(chosen('path'), ['byPath']);
    assert.deepEqual(chosen('subdomain, header'), ['bySubdomain', 'byHeader']);
    assert.deepEqual(chosen('path,subdomain,header,session,claim'), ['byPath', 'bySubdomain', 'byHeader', 'bySession', 'byClaim']);
    for (const symbol of chosen('path,subdomain,header,session,claim')) assert.match(platform, new RegExp(`#if \\(${symbol}\\b`));
  });
  test('another word switches on nothing: the app says so when it starts', () => assert.deepEqual(chosen('paths,none'), []));
});

describe('local tools in the solution (#197)', () => {
  test('publishing the solution skips them: they are never deployed', () => {
    for (const app of ['templates/app', 'samples/Ticketing']) {
      const tools = new URL(`../../${app}/tools/`, import.meta.url);
      const projects = readdirSync(tools).filter((tool) => existsSync(new URL(`${tool}/${tool}.csproj`, tools)));
      assert.ok(projects.includes('FakeOidc'));
      for (const tool of projects) assert.match(readFileSync(new URL(`${tool}/${tool}.csproj`, tools), 'utf8'), /<IsPublishable>false<\/IsPublishable>/, `${app}/tools/${tool}`);
    }
  });
});

test('operationOf cuts one operation with the schemas it uses out of an OpenAPI document', () => {
  const document = {
    openapi: '3.2.0', info: { title: 'Host' },
    paths: {
      '/api/catalog/products': { get: { operationId: 'ListProducts', responses: { 200: { schema: { $ref: '#/components/schemas/Page' } } } }, post: { operationId: 'AddProduct' } },
      '/api/other': { get: { operationId: 'Other' } },
    },
    components: { schemas: { Page: { items: { $ref: '#/components/schemas/Item' } }, Item: { type: 'object' }, Unused: {} } },
  };
  assert.deepEqual(operationOf(document, 'ListProducts'), {
    paths: { '/api/catalog/products': { get: document.paths['/api/catalog/products'].get } },
    components: { schemas: { Item: { type: 'object' }, Page: { items: { $ref: '#/components/schemas/Item' } } } },
  });
  assert.throws(() => operationOf(document, 'Missing'), /Missing/);
});

for (const app of ['templates/app/src/web/app', 'samples/Ticketing/src/web/app', 'src/web/playground']) {
  test(`${app}: the build runs Vite before tsc, so a stale ui.gen.ts is rewritten before it is checked (ADR-0040)`, () => {
    const { scripts } = JSON.parse(readFileSync(new URL(`../../${app}/package.json`, import.meta.url), 'utf8').replace(/^\/\/#.*$/gm, ''));
    assert.match(scripts.build, /vite build && tsc -p tsconfig\.json$/);
  });
}

test('app template locale files parse with the conditional blocks removed (no trailing comma, #434)', () => {
  for (const file of ['en', 'nl']) {
    const text = readFileSync(new URL(`../../templates/app/src/web/app/src/locales/${file}.json`, import.meta.url), 'utf8');
    assert.doesNotThrow(() => JSON.parse(text.replace(/^\s*\/\/#.*$/gm, '')), `${file}.json with every condition true`);
    const without = text.replace(/^\s*\/\/#if \(tenantDb && bff\)\n[\s\S]*?\n\s*\/\/#endif\n/m, '').replace(/^\s*\/\/#.*$/gm, '');
    assert.doesNotThrow(() => JSON.parse(without), `${file}.json without tenantDb`);
  }
});

test('app template requires the first password pepper in Development only, so it can be removed after a change (#232)', () => {
  const host = readFileSync(new URL('../../templates/app/src/ModeratoApp.Host/Setup/SignIn.cs', import.meta.url), 'utf8');
  assert.match(host, /if \(builder\.Environment\.IsDevelopment\(\)\)\r?\n\s+builder\.AddModeratoSharedSecret\(IdentityModuleBuilder\.PasswordPepperKey\);/);
  assert.equal(host.match(/PasswordPepperKey/g).length, 1);
});
