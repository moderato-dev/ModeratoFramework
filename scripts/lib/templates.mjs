// Pure helpers for scripts/template-smoke.mjs: the manual edits that dotnet new moderato-module / moderato-feature print as
// instructions (templates/module/src/ModeratoModule/README.md, the "Wire-up" comment of a generated *Endpoint.cs), as text transforms.
// A new module needs no Migrator or host edit: both AddReferencedModules() (host and Migrator) are generated.
// The smoke test applies them exactly as a developer would, so an instruction that no longer works fails the smoke test.

const insertAfter = (text, marker, line) => {
  if (!text.includes(marker)) throw new Error(`Marker not found: ${marker}`);
  return text.replace(marker, `${marker}\n${line}`);
};

const prependUsings = (text, usings) =>
  usings.filter((u) => !new RegExp(`^using ${u.replaceAll(".", "\\.")};`, "m").test(text)).map((u) => `using ${u};`).join('\n').replace(/(.+)/s, '$1\n') + text;

/** `Moderato:Http:Clients:<kebab>` entry the host needs when the module was generated with --integration. */
export function addHttpClientSetting(appsettings, clientName, baseAddress) {
  const settings = JSON.parse(appsettings);
  settings.Moderato.Http = { Clients: { ...(settings.Moderato.Http?.Clients ?? {}), [clientName]: { BaseAddress: baseAddress } } };
  return JSON.stringify(settings, null, 2) + '\n';
}

/** Module edits for a new use case (the "Wire-up" comment of the generated endpoint); `allowAnonymous`: no permission to list. */
export function wireFeatureIntoModule({ module, area, feature, allowAnonymous = false }, files) {
  let moduleSource = files.module;
  moduleSource = insertAfter(moduleSource, '// Handlers: one AddScoped per use case.', `        services.AddScoped<${feature}Handler>();`);
  moduleSource = insertAfter(moduleSource, /\/\/ Endpoints: one Map per use case.*/.exec(moduleSource)?.[0] ?? '// Endpoints', `        app.Map<${feature}Endpoint>();`);
  moduleSource = prependUsings(moduleSource, [`${module}.Api.${area}`, `${module}.Application.${area}`]);
  if (allowAnonymous) return { module: moduleSource, permissions: files.permissions };
  // One entry per line (as Banking): a one-line list of several use cases passes the line limit (MOD0903).
  const permissions = files.permissions.replace(/All \{ get; \} =\s*\[([^\]]*)\];/, (_, current) => {
    const entries = [...current.split(',').map((e) => e.trim()).filter(Boolean), `${feature}Permissions.Required`];
    return `All { get; } =\n        [\n${entries.map((e) => `            ${e}`).join(',\n')}\n        ];`;
  });
  if (permissions === files.permissions) throw new Error('Permissions class: All not found');
  return { module: moduleSource, permissions: prependUsings(permissions, [`${module}.Application.Contracts.${area}`]) };
}

/** Adds a translation to a locales/<language>.json text. */
export function addTranslation(localeJson, key, text) {
  const locale = JSON.parse(localeJson);
  locale[key] = text;
  return JSON.stringify(locale, null, 2) + '\n';
}

/** Kebab-case, as the templates' kebabCase form: OrderItems -> order-items, HRModule -> hr-module; a run of digits is a word. */
export const kebab = (pascal) => pascal.replace(/(?<=[a-z])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])|(?<=[A-Za-z])(?=\d)|(?<=\d)(?=[A-Za-z])/g, '-').toLowerCase();

/** camelCase of a kebab-case name, as the frontend generator spells it: customer-notes -> customerNotes. */
export const camel = (kebabName) => kebabName.replace(/-([a-z0-9])/g, (_, c) => c.toUpperCase());

/**
 * Web app edits for a new frontend feature (the "Next:" of `pnpm gen:feature`; templates/app/src/web/app/src/features.ts):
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

/** One operation of an OpenAPI document with the schemas it uses (sorted by name): the backend side of a contract test. */
export function operationOf(document, operationId) {
  for (const [path, item] of Object.entries(document.paths)) {
    const found = Object.entries(item).find(([, operation]) => operation?.operationId === operationId);
    if (!found) continue;
    const schemas = {};
    const visit = (node) => {
      for (const [, name] of JSON.stringify(node).matchAll(/"#\/components\/schemas\/([^"/]+)"/g)) {
        if (name in schemas) continue;
        schemas[name] = document.components.schemas[name];
        visit(schemas[name]);
      }
    };
    visit(found[1]);
    return {
      paths: { [path]: Object.fromEntries([found]) },
      components: { schemas: Object.fromEntries(Object.entries(schemas).sort(([a], [b]) => (a < b ? -1 : 1))) },
    };
  }
  throw new Error(`The OpenAPI document has no operation ${operationId}.`);
}
