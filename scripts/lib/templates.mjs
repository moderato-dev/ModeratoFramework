// Pure helpers for scripts/template-smoke.mjs: the manual edits that dotnet new moderato-module / moderato-feature print as
// instructions (templates/module/src/ModeratoModule/README.md, the "Wire-up" comment of a generated *Endpoint.cs), as text transforms.
// The smoke test applies them exactly as a developer would, so an instruction that no longer works fails the smoke test.

const insertAfter = (text, marker, line) => {
  if (!text.includes(marker)) throw new Error(`Marker not found: ${marker}`);
  return text.replace(marker, `${marker}\n${line}`);
};

const prependUsings = (text, usings) =>
  usings.filter((u) => !new RegExp(`^using ${u.replaceAll(".", "\\.")};`, "m").test(text)).map((u) => `using ${u};`).join('\n').replace(/(.+)/s, '$1\n') + text;

/** Composition and Migrator edits for a new module (README of the module template). `module` is PascalCase. */
export function wireModuleIntoHost({ module }, files) {
  const composition = files.composition
    .replace(/^([ \t]*)if \(HostSettings\.HasModules\)$/m, `$1builder.AddModule<${module}Module>();\n$1if (HostSettings.HasModules)`);
  if (composition === files.composition) throw new Error('AppComposition.cs: "if (HostSettings.HasModules)" not found');
  const settings = files.settings.replace(/AuditedModules \{ get; \} = \[(.*?)\];/, (_, current) =>
    `AuditedModules { get; } = [${[current, `${module}.Domain.Shared.${module}Names.Module`].filter(Boolean).join(', ')}];`);
  if (settings === files.settings) throw new Error('HostSettings.cs: AuditedModules not found');
  const migrate =
    `        cancellationToken.ThrowIfCancellationRequested();\n` +
    `        ${module}.Database.Migrations.${module}Migrations.MigrateUp(` +
    `ConnectionString(configuration, ${module}.Domain.Shared.${module}Names.ConnectionStringName), loggerFactory);`;
  const migrations = files.migrations.replace(/^(\s*)cancellationToken\.ThrowIfCancellationRequested\(\);\n(\s*)AuditMigrations\.MigrateUp\(/m, `${migrate}\n$1cancellationToken.ThrowIfCancellationRequested();\n$2AuditMigrations.MigrateUp(`);
  if (migrations === files.migrations) throw new Error('Migrator DatabaseMigrations.cs: AuditMigrations.MigrateUp call not found');
  return { composition: prependUsings(composition, ['Moderato.Modularity', `${module}.Module`]), settings, migrations };
}

/** `Moderato:Http:Clients:<kebab>` entry the host needs when the module was generated with --integration. */
export function addHttpClientSetting(appsettings, clientName, baseAddress) {
  const settings = JSON.parse(appsettings);
  settings.Moderato.Http = { Clients: { ...(settings.Moderato.Http?.Clients ?? {}), [clientName]: { BaseAddress: baseAddress } } };
  return JSON.stringify(settings, null, 2) + '\n';
}

/** Module edits for a new use case (the "Wire-up" comment of the generated endpoint). */
export function wireFeatureIntoModule({ module, area, feature }, files) {
  let moduleSource = files.module;
  moduleSource = insertAfter(moduleSource, '// Handlers: one AddScoped per use case.', `        services.AddScoped<${feature}Handler>();`);
  moduleSource = insertAfter(moduleSource, /\/\/ Endpoints: one Map per use case.*/.exec(moduleSource)?.[0] ?? '// Endpoints', `        app.Map<${feature}Endpoint>();`);
  moduleSource = prependUsings(moduleSource, [`${module}.Api.${area}.${feature}`, `${module}.Application.${area}.${feature}`]);
  const permissions = files.permissions.replace(/All \{ get; \} = \[(.*?)\];/, (_, current) =>
    `All { get; } = [${[current, `${feature}Permissions.Required`].filter(Boolean).join(', ')}];`);
  if (permissions === files.permissions) throw new Error('Permissions class: All not found');
  return { module: moduleSource, permissions: prependUsings(permissions, [`${module}.Application.Contracts.${area}`]) };
}

/** Adds a translation to a locales/<language>.json text. */
export function addTranslation(localeJson, key, text) {
  const locale = JSON.parse(localeJson);
  locale[key] = text;
  return JSON.stringify(locale, null, 2) + '\n';
}

/** Kebab-case, as the templates' kebabCase form: OrderItems -> order-items. */
export const kebab = (pascal) => pascal.replace(/([a-z0-9])([A-Z])/g, '$1-$2').toLowerCase();

/** camelCase of a kebab-case name, as the frontend generator spells it: customer-notes -> customerNotes. */
export const camel = (kebabName) => kebabName.replace(/-([a-z0-9])/g, (_, c) => c.toUpperCase());

/**
 * Web app edits for a new frontend feature (the "Next:" of `pnpm gen:feature`; templates/app/src/js/apps/web/src/features.ts):
 * the package dependency, and the feature, its import and its messages in features.ts.
 */
export function wireFeatureIntoWebApp({ scope, feature }, files) {
  const pkg = `${scope}/features-${feature}`;
  const name = camel(feature);
  const manifest = JSON.parse(files.packageJson);
  manifest.dependencies = { ...manifest.dependencies, [pkg]: 'workspace:*' };
  const before = (text, marker, line) => {
    if (!text.includes(marker)) throw new Error(`features.ts: "${marker}" not found`);
    return text.replace(marker, `${line}${marker}`);
  };
  let source = files.features;
  source = before(source, '// features:import', `import { ${name}Feature, ${name}Messages } from '${pkg}';\n`);
  source = before(source, '// features:list', `${name}Feature,\n  `);
  source = before(source, '// features:messages', `${name}Messages,\n  `);
  return { packageJson: JSON.stringify(manifest, null, 2) + '\n', features: source };
}
