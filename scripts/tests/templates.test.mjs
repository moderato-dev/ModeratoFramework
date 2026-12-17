import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { wireModuleIntoHost, wireFeatureIntoModule, wireFeatureIntoWebApp, addTranslation, addHttpClientSetting, kebab } from '../lib/templates.mjs';

const host = {
  composition: 'var x = 1;\n        if (HostSettings.HasModules)\n            builder.AddAuditModule(a);\n',
  settings: 'public static IReadOnlyList<string> AuditedModules { get; } = [];',
  migrations: 'x();\n        cancellationToken.ThrowIfCancellationRequested();\n        AuditMigrations.MigrateUp(ConnectionString(), loggerFactory);',
};

describe('wireModuleIntoHost', () => {
  test('adds the module, its audit entry and its migration, with the usings', () => {
    const wired = wireModuleIntoHost({ module: 'Catalog' }, host);
    assert.match(wired.composition, /^using Moderato.Modularity;\nusing Catalog.Module;\n/);
    assert.match(wired.composition, /\n        builder.AddModule<CatalogModule>\(\);\n        if \(HostSettings.HasModules\)/);
    assert.match(wired.settings, /AuditedModules \{ get; \} = \[Catalog.Domain.Shared.CatalogNames.Module\];/);
    assert.match(wired.migrations, /cancellationToken\.ThrowIfCancellationRequested\(\);\n        Catalog\.Database\.Migrations\.CatalogMigrations\.MigrateUp\(.*, loggerFactory\);\n        cancellationToken\.ThrowIfCancellationRequested\(\);\n        AuditMigrations\.MigrateUp\(/);
  });
  test('a second module is appended to the audited modules', () => {
    const first = wireModuleIntoHost({ module: 'Catalog' }, host);
    const second = wireModuleIntoHost({ module: 'Orders' }, { ...host, settings: first.settings });
    assert.match(second.settings, /= \[Catalog.Domain.Shared.CatalogNames.Module, Orders.Domain.Shared.OrdersNames.Module\];/);
  });
  test('fails loudly when the host no longer has the lines the instructions name', () =>
    assert.throws(() => wireModuleIntoHost({ module: 'Catalog' }, { ...host, composition: 'nothing' }), /AppComposition.cs/));
});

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
