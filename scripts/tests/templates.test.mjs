import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { wireFeatureIntoModule, wireFeatureIntoWebApp, addTranslation, addHttpClientSetting, kebab } from '../lib/templates.mjs';

describe('wireFeatureIntoModule', () => {
  const files = {
    module: 'class M\n        // Handlers: one AddScoped per use case.\n        // Endpoints: one Map per use case, e.g. app.Map<X>();\n}',
    permissions: 'public static IReadOnlyList<string> All { get; } = [];',
  };
  test('registers handler and endpoint and lists the permission', () => {
    const wired = wireFeatureIntoModule({ module: 'Catalog', area: 'Products', feature: 'AddProduct' }, files);
    assert.match(wired.module, /Handlers: one AddScoped per use case\.\n        services.AddScoped<AddProductHandler>\(\);/);
    assert.match(wired.module, /app.Map<AddProductEndpoint>\(\);/);
    assert.match(wired.module, /^using Catalog.Api.Products.AddProduct;\nusing Catalog.Application.Products.AddProduct;\n/);
    assert.match(wired.permissions, /= \[AddProductPermissions.Required\];/);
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

test('kebab matches the templates kebabCase form', () => assert.equal(kebab('OrderItems'), 'order-items'));

test('a second use case of the same area does not repeat the usings', () => {
  const files = { module: '// Handlers: one AddScoped per use case.\n// Endpoints: one Map per use case.\n', permissions: 'All { get; } = [];' };
  const first = wireFeatureIntoModule({ module: 'Catalog', area: 'Products', feature: 'AddProduct' }, files);
  const second = wireFeatureIntoModule({ module: 'Catalog', area: 'Products', feature: 'ListProducts' }, first);
  assert.equal(second.permissions.match(/using Catalog.Application.Contracts.Products;/g).length, 1);
  assert.equal(second.module.match(/using Catalog.Api.Products.AddProduct;/g).length, 1);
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
