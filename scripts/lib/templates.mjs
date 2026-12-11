// Pure helpers for scripts/template-smoke.mjs: the manual edits that dotnet new moderato-module / moderato-feature print as
// instructions (templates/module/src/ModeratoModule/README.md, the "Wire-up" comment of a generated *Endpoint.cs), as text transforms.
// The smoke test applies them exactly as a developer would, so an instruction that no longer works fails the smoke test.

const insertAfter = (text, marker, line) => {
  if (!text.includes(marker)) throw new Error(`Marker not found: ${marker}`);
  return text.replace(marker, `${marker}\n${line}`);
};

const prependUsings = (text, usings) =>
  usings.filter((u) => !new RegExp(`^using ${u.replaceAll(".", "\\.")};`, "m").test(text)).map((u) => `using ${u};`).join('\n').replace(/(.+)/s, '$1\n') + text;

/** Host edits for a new module (README of the module template). `app` and `module` are PascalCase names. */
export function wireModuleIntoHost({ module }, files) {
  const program = files.program
    .replace(/^if \(HostSettings\.HasModules\)$/m, `builder.AddModule<${module}Module>();\nif (HostSettings.HasModules)`);
  if (program === files.program) throw new Error('Program.cs: "if (HostSettings.HasModules)" not found');
  const settings = files.settings.replace(/AuditedModules \{ get; \} = \[(.*?)\];/, (_, current) =>
    `AuditedModules { get; } = [${[current, `${module}.Domain.Shared.${module}Names.Module`].filter(Boolean).join(', ')}];`);
  if (settings === files.settings) throw new Error('HostSettings.cs: AuditedModules not found');
  const migrate =
    `        ${module}.Infrastructure.Database.Migrations.${module}Migrations.MigrateUp(` +
    `HostSettings.ConnectionString(configuration, ${module}.Domain.Shared.${module}Names.ConnectionStringName));`;
  const migrations = files.migrations.replace(/^(\s*)MigrateAudit\(/m, `${migrate}\n$1MigrateAudit(`);
  if (migrations === files.migrations) throw new Error('DatabaseMigrations.cs: MigrateAudit call not found');
  return { program: prependUsings(program, ['Moderato.Modularity', `${module}.Module`]), settings, migrations };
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
