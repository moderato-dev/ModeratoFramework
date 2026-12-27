// Pure helpers for scripts/new-package.mjs: names, file contents, solution and Sdk.props edits.
import { posix } from 'node:path';
import { normalizeEol } from './frontmatter.mjs';
import { kebab } from './templates.mjs';

const NAME = /^[A-Z][A-Za-z0-9]*(\.[A-Z][A-Za-z0-9]*)*$/;

/** `Results` or `Moderato.Results` → `Moderato.Results`. */
export function packageId(name) {
  const id = name?.startsWith('Moderato.') ? name : `Moderato.${name}`;
  if (!name || !NAME.test(id)) throw new Error(`Invalid package name "${name}": use dotted PascalCase, e.g. Jobs.InMemory`);
  return id;
}

const USAGE = 'Usage: node scripts/new-package.mjs <Name> [--analyzer | --meta] [--no-tests] [--ref <Name>[,<Name>]]...';

export function parseNewPackageArgs(argv) {
  const out = { id: undefined, analyzer: false, meta: false, tests: true, refs: [] };
  for (let i = 0; i < argv.length; i++) {
    const a = argv[i];
    if (a === '--analyzer') out.analyzer = true;
    else if (a === '--meta') { out.meta = true; out.tests = false; }
    else if (a === '--no-tests') out.tests = false;
    else if (a === '--ref') {
      const value = argv[++i];
      if (!value || value.startsWith('--')) throw new Error('--ref needs a package name');
      out.refs.push(...value.split(',').map((r) => packageId(r.trim())));
    } else if (a.startsWith('--')) throw new Error(`Unknown option ${a}\n${USAGE}`);
    else if (out.id) throw new Error(USAGE);
    else out.id = packageId(a);
  }
  if (!out.id) throw new Error(USAGE);
  if (out.analyzer && out.meta) throw new Error('--analyzer and --meta cannot be used together');
  return out;
}

// ADR-0042 package levels: the one home of the level table. Levels 0-3; tooling (no runtime references) and
// bundles (Layer.*, no code) stand outside. Names without `Moderato.`; the suffix rule wins over the table.
const LEVEL_TABLE = {
  0: ['Results', 'StronglyTypedValues', 'StronglyTypedValues.Generators', 'Contracts', 'Localization.Generators'],
  1: ['Domain', 'Context', 'Authorization', 'Modularity', 'Modularity.Generators', 'Localization', 'MultiTenancy', 'Units', 'Auditing', 'Jobs', 'Jobs.InMemory', 'Messaging', 'Messaging.InProcess', 'Files', 'Files.FileSystem', 'Settings', 'Mail', 'Notifications', 'Notifications.Inbox', 'WebPush'],
  2: ['Http', 'ServiceDefaults', 'Migrations', 'Jobs.Hangfire', 'Messaging.AzureServiceBus', 'Files.AzureBlob', 'Files.S3', 'Settings.AzureKeyVault', 'Mail.Messaging', 'Mail.Smtp', 'Mail.AzureCommunication', 'Mail.Templates', 'Notifications.Messaging', 'Notifications.Mail', 'Notifications.Push'],
};
const SUFFIX_LEVEL = { Primitives: 0, Abstractions: 1, AspNetCore: 2, EntityFrameworkCore: 2 };
const TECHNOLOGIES = ['AspNetCore', 'EntityFrameworkCore'];
// Families that sit on one level as a whole (family = the name segment after `Moderato.`).
const FAMILY_LEVEL = { Hosting: 2, AspNetCore: 2, EntityFrameworkCore: 2, Testing: 2, Modules: 3, Layer: 'bundle', Sdk: 'tooling', Analyzers: 'tooling', Templates: 'tooling', Cli: 'tooling' };
// Level-1 packages every level-1 package may use.
const FOUNDATIONS = ['Domain', 'Context', 'Modularity', 'Localization'];
// The frontend of a framework module: `@moderato-dev/module-<module>` (ADR-0012).
const MODULE_PACKAGE = /^@moderato-dev\/module-/;
const JS_LEVEL = {
  'ui-contracts': 0, 'ui-markdown-contracts': 1, api: 1, i18n: 1, 'ui-tailwind': 2, 'ui-markdown': 2, shell: 2, account: 2,
  tsconfig: 'tooling', 'eslint-config': 'tooling', 'size-budget': 'tooling', generators: 'tooling', 'ui-story-tests': 'tooling', 'storybook-tailwind': 'tooling',
};

/** Level of a `Moderato.*` or `@moderato-dev/*` package: 0-3, 'tooling', 'bundle', or undefined (not in the table). */
export function packageLevel(id) {
  if (MODULE_PACKAGE.test(id)) return 3;
  if (id.startsWith('@moderato-dev/')) return JS_LEVEL[id.slice('@moderato-dev/'.length)];
  const name = id.replace(/^Moderato\./, '');
  const segments = name.split('.');
  if (segments.length > 1 && segments.at(-1) in SUFFIX_LEVEL) return SUFFIX_LEVEL[segments.at(-1)];
  const level = Object.keys(LEVEL_TABLE).find((l) => LEVEL_TABLE[l].includes(name));
  return level === undefined ? FAMILY_LEVEL[segments[0]] : Number(level);
}

// Family: `Jobs` for Moderato.Jobs.InMemory; the technology for Moderato.Files.AspNetCore, so it uses AspNetCore.Endpoints but never
// Files.EntityFrameworkCore; a module (`Modules.Audit`) for level 3; the package itself in src/web.
const family = (id) => {
  if (id.startsWith('@moderato-dev/')) return id;
  const segments = id.replace(/^Moderato\./, '').split('.');
  const [first, second] = segments;
  if (first === 'Modules') return `Modules.${second}`;
  return first !== 'Testing' && TECHNOLOGIES.includes(segments.at(-1)) ? segments.at(-1) : first;
};

/** Why `from` may not reference `to` under ADR-0042 (names both packages and the rule), or undefined when allowed. */
export function levelRuleViolation(from, to) {
  const [lf, lt] = [packageLevel(from), packageLevel(to)];
  if (lf === undefined || lt === undefined) return `${lf === undefined ? from : to} has no level: add it to the level table in scripts/lib/packages.mjs (${from} -> ${to})`;
  if (typeof lf !== 'number') return undefined;
  if (typeof lt !== 'number') return `${from} (level ${lf}) references ${to} (${lt}): only bundles reference a bundle; tooling is never a runtime dependency`;
  if (family(to) === 'Testing' && family(from) !== 'Testing') return `${from} references ${to}: only tests reference Testing packages`;
  if (family(to) === 'Modules.Audit' && family(from).startsWith('Modules.') && family(from) !== 'Modules.Audit') return `${from} references ${to}: a module audits through Moderato.Auditing, never through the audit module (ADR-0004)`;
  if (lt > lf) return `${from} (level ${lf}) references ${to} (level ${lt}): a higher level; a package references only lower levels`;
  if (lt < lf || lf === 0 || family(from) === family(to)) return undefined;
  // Test support and the host composition (Moderato.Hosting, ADR-0051) compose a host from the level-2 integrations, as an app does.
  if (lf === 2 && ['Testing', 'Hosting'].includes(family(from))) return undefined;
  const short = to.replace(/^Moderato\./, '');
  if (lf === 1 && (short.endsWith('.Abstractions') || FOUNDATIONS.includes(short))) return undefined;
  if (lf === 3 && short.endsWith('.Contracts')) return undefined;
  const rule = {
    1: "on level 1 only the own family, another family's .Abstractions or a foundation (Domain, Context, Modularity, Localization)",
    2: 'on level 2 only the own family (Testing and Hosting may compose the others)',
    3: 'on level 3 another module only through its contracts',
  }[lf];
  return `${from} references ${to} on the same level ${lf}: ${rule}`;
}

// Solution folders follow the levels; Testing (level 2) keeps its own folder to find.
export const FOLDERS = ['/Build/', '/Level0/', '/Level1/', '/Level2/', '/Modules/', '/Testing/', '/Layers/', '/Templates/', '/Solution Items/'];

export function solutionFolder(id) {
  const level = packageLevel(id);
  if (level === undefined) throw new Error(`${id} has no package level: add it to the level table in scripts/lib/packages.mjs (ADR-0042)`);
  if (level === 'tooling') return ['Moderato.Templates', 'Moderato.Cli'].includes(id) ? '/Templates/' : '/Build/';
  if (level === 'bundle') return '/Layers/';
  if (level === 3) return '/Modules/';
  return family(id) === 'Testing' ? '/Testing/' : `/Level${level}/`;
}

const SOURCES = 'src/dotnet';
const MODULES = `${SOURCES}/Modules`;
const MODULE_PROJECT = /^Moderato\.Modules\.([^.]+)/;
const MODULE_MANIFEST = /^src\/dotnet\/Modules\/([^/]+)\/web\/package\.json$/;

// ADR-0012 groups: the one home of the group table. Everything of a family lies in one folder under Modules/, with the framework module of that name.
const MODULE_FAMILIES = {
  Auditing: 'Audit', Files: 'Files', Idempotency: 'Idempotency', Jobs: 'Jobs', Localization: 'Localization', Mail: 'Mail', Messaging: 'Messaging',
  MultiTenancy: 'MultiTenancy', Notifications: 'Notifications', Settings: 'Settings', Units: 'Units',
};
const GROUP_OF_FAMILY = {
  Layer: 'Layers', AspNetCore: 'AspNetCore', EntityFrameworkCore: 'EntityFrameworkCore',
  Sdk: 'Tooling', Analyzers: 'Tooling', Cli: 'Tooling', Templates: 'Tooling', Testing: 'Tooling',
  Authorization: 'Core', Context: 'Core', Contracts: 'Core', Domain: 'Core', Hosting: 'Core', Http: 'Core', Migrations: 'Core', Modularity: 'Core',
  Results: 'Core', ServiceDefaults: 'Core', StronglyTypedValues: 'Core', WebPush: 'Core',
};

/** The folder of a package under src/dotnet: `Core`, `Modules/Files`, ... Refuses a family that is not in the table. */
export function packageGroup(id) {
  const module = MODULE_PROJECT.exec(id)?.[1];
  if (module) return `Modules/${module}`;
  const [name] = id.replace(/^Moderato\./, '').split('.');
  if (name in MODULE_FAMILIES) return `Modules/${MODULE_FAMILIES[name]}`;
  if (name in GROUP_OF_FAMILY) return GROUP_OF_FAMILY[name];
  throw new Error(`${id} has no group folder: add its family to the group table in scripts/lib/packages.mjs (ADR-0012)`);
}

/** The folder of a project: a framework module keeps its packages and their tests together (ADR-0012); other tests lie under tests/. */
const projectFolder = (name) => (name.endsWith('.Tests') && !MODULE_PROJECT.test(name) ? `tests/${name}` : `${SOURCES}/${packageGroup(name)}/${name}`);

export const packagePaths = (id) => {
  const folder = projectFolder(id);
  return {
    project: `${folder}/${id}.csproj`,
    marker: `${folder}/AssemblyMarker.cs`,
    publicApiShipped: `${folder}/PublicAPI.Shipped.txt`,
    publicApiUnshipped: `${folder}/PublicAPI.Unshipped.txt`,
    testProject: `${projectFolder(`${id}.Tests`)}/${id}.Tests.csproj`,
    doc: `claude/plugins/moderato-dotnet/skills/packages/references/${id}.md`,
  };
};

/** One message per package under src/dotnet, and per `Moderato.Modules.*` project anywhere, outside its group folder (root-relative POSIX paths). */
export const misplacedProjects = (files) => files
  .map((file) => ({ file, name: posix.basename(file, '.csproj') }))
  .filter(({ file, name }) => (MODULE_PROJECT.test(name) || file.startsWith(`${SOURCES}/`)) && file !== `${projectFolder(name)}/${name}.csproj`)
  .map(({ file, name }) => `${file}: belongs in ${projectFolder(name)}/`);

/** One message per `@moderato-dev/module-*` package (`{ manifest, name }`) outside `src/dotnet/Modules/<Module>/web/`, or another package inside it. */
export const misplacedModulePackages = (packages) => packages.flatMap(({ manifest, name }) => {
  const module = MODULE_MANIFEST.exec(manifest)?.[1];
  if (!module) return MODULE_PACKAGE.test(name) ? [`${manifest}: ${name} belongs in ${MODULES}/<Module>/web/ of its own module`] : [];
  const expected = `@moderato-dev/module-${kebab(module)}`;
  return name === expected ? [] : [`${manifest}: the frontend of module ${module} is named ${expected}, not ${name}`];
});

const projectReference = (from, id, attributes = '') =>
  `<ProjectReference Include="${posix.relative(projectFolder(from), packagePaths(id).project)}"${attributes} />`;

const itemGroup = (lines) => (lines.length ? ['  <ItemGroup>', ...lines.map((l) => `    ${l}`), '  </ItemGroup>'] : []);
const propertyGroup = (lines) => (lines.length ? ['  <PropertyGroup>', ...lines.map((l) => `    ${l}`), '  </PropertyGroup>'] : []);
const project = (...groups) => ['<Project Sdk="Microsoft.NET.Sdk">', ...groups.flat(), '</Project>', ''].join('\n');

// ADR-0042 / #125: a package <Description> starts with the project layer it is for ("For Domain.Shared, contracts: ...").
const LAYER_WORDS = /^For (the )?(.{0,40}?\b)?(Domain\.Shared|Domain|contracts?|Application|application code|Api|Module|Infrastructure|host|web host|tests?|test projects?|integration test projects?)\b/i;

/** The problem with a package's `<Description>`, or undefined. Tooling (Sdk, Analyzers, Templates, Cli) only needs one. */
export function descriptionViolation(id, description) {
  if (!description?.trim()) return `${id} has no <Description>`;
  if (packageLevel(id) === 'tooling') return undefined;
  return LAYER_WORDS.test(description) ? undefined : `${id}: <Description> must start with the project layer it is for ("For Domain.Shared, contracts: ..."), found "${description.slice(0, 50)}"`;
}

/** Package project: everything else (framework, strictness, packing, README) comes from src/dotnet/Directory.Build.*. */
export function packageCsproj({ id, analyzer = false, meta = false, refs = [] }) {
  // Layer first (descriptionViolation): replace the placeholder text, keep "For <layer>:".
  const props = ['<Description>For the Module project: what the package does.</Description>'];
  if (analyzer) props.push('<TargetFramework>netstandard2.0</TargetFramework>', '<IsRoslynComponent>true</IsRoslynComponent>');
  if (meta) props.push(
    '<!-- Meta-package: no code, only dependencies on its parts. -->',
    '<IncludeBuildOutput>false</IncludeBuildOutput>',
    '<NoWarn>$(NoWarn);NU5128</NoWarn>',
  );
  // Meta-packages pass analyzers and generators of their parts through (default would exclude them).
  const privateAssets = meta ? ' PrivateAssets="none"' : '';
  const references = refs.map((r) => projectReference(id, r, privateAssets));
  return project(propertyGroup(props), itemGroup(references));
}

export const testCsproj = ({ id }) => project(
  propertyGroup(['<IsTestProject>true</IsTestProject>']),
  itemGroup(['<PackageReference Include="xunit.v3" />', projectReference(`${id}.Tests`, id)]),
);

export const assemblyMarker = (id) => [
  `namespace ${id};`,
  '',
  '/// <summary>Placeholder so the skeleton compiles; remove it once the package has real types.</summary>',
  'internal static class AssemblyMarker',
  '{',
  '}',
  '',
].join('\n');

/** PublicApiAnalyzers files (src/dotnet/Directory.Build.targets): only packages that ship an assembly to compile against. */
export const tracksPublicApi = ({ analyzer, meta }) => !analyzer && !meta;
export const publicApiFile = '#nullable enable\n';

// #28: like the native AddDbContext, a registration on the services or a host builder is Add*; Get* only reads;
// Replace* swaps one already registered (native services.Replace), e.g. an adapter in a test fixture.
// Map*/Use* on the built app or the endpoints and Use* on a Moderato builder are other receivers, so not checked.
const registrationReceiver = /^static ([\w.]+?)\.(\w+)(?:<[^>]*>)?\(this (?:Microsoft\.Extensions\.DependencyInjection\.IServiceCollection|Microsoft\.Extensions\.Hosting\.IHostApplicationBuilder|Microsoft\.AspNetCore\.Builder\.WebApplicationBuilder|Microsoft\.Extensions\.Hosting\.IHostBuilder)!? /;

// A C# 14 extension block on the same receivers: `X.extension(IServiceCollection!).M(...)`.
const extensionBlockRegistration = /^([\w.]+?)\.extension\((?:Microsoft\.Extensions\.DependencyInjection\.IServiceCollection|Microsoft\.Extensions\.Hosting\.IHostApplicationBuilder|Microsoft\.AspNetCore\.Builder\.WebApplicationBuilder|Microsoft\.Extensions\.Hosting\.IHostBuilder)!?\)\.(\w+)(?:<[^>]*>)?\(/;

/** A PublicAPI.*.txt line that registers services under another name than Add*: the message, else undefined. */
export function registrationNameViolation(line) {
  const match = registrationReceiver.exec(line) ?? extensionBlockRegistration.exec(line);
  if (!match || /^(Add|Get|Replace)[A-Z]/.test(match[2])) return undefined;
  return `${match[1]}.${match[2]}: a registration on the services or a host builder is named Add* (#28), like AddDbContext`;
}

// PublicAPI files drop `where` clauses, so `this TBuilder` constrained to a host builder is read from the source.
const genericRegistration = /public static [^(;{]*?\b(\w+)<[^>]*>\(\s*this (\w+) \w+(?:(?!=>)[^{;])*?\bwhere \2\s*:\s*(?:[\w.]+\.)?(IServiceCollection|IHostApplicationBuilder|WebApplicationBuilder|IHostBuilder)\b/g;

/** C# source: one message per generic extension constrained to a host builder whose name is not Add* or Get*. */
export function genericRegistrationViolations(source, file) {
  return [...source.matchAll(genericRegistration)]
    .filter(([, name]) => !/^(Add|Get|Replace)[A-Z]/.test(name))
    .map(([, name, , receiver]) => `${file}: ${name} extends a ${receiver}: a registration is named Add* (#28), like AddDbContext`);
}

/** Package doc from `_template.md`: name filled in, other placeholders kept, skeleton status under the title. */
export function packageDoc(template, id) {
  const text = normalizeEol(template).replaceAll('Moderato.<Name>', id);
  return text.replace(/^(# .+\n)/, '$1\nStatus: skeleton, not implemented yet.\n');
}

/** Adds projects to a folder of an .slnx; folders in layer order, projects sorted; idempotent. */
export function addProjectsToSlnx(slnx, folder, paths) {
  const text = normalizeEol(slnx);
  const folders = new Map();
  const re = /  <Folder Name="([^"]+)">\n([\s\S]*?)  <\/Folder>\n/g;
  for (const [, name, body] of text.matchAll(re)) folders.set(name, body.split('\n').filter(Boolean));
  const entries = folders.get(folder) ?? [];
  for (const p of paths) {
    const line = `    <Project Path="${p}" />`;
    if (!entries.includes(line)) entries.push(line);
  }
  const files = entries.filter((l) => !l.includes('<Project '));
  const projects = entries.filter((l) => l.includes('<Project ')).sort((a, b) => a.localeCompare(b, 'en'));
  folders.set(folder, [...files, ...projects]);
  const rank = (n) => (FOLDERS.includes(n) ? FOLDERS.indexOf(n) : FOLDERS.length);
  const ordered = [...folders.keys()].sort((a, b) => rank(a) - rank(b) || a.localeCompare(b, 'en'));
  const body = ordered.map((n) => `  <Folder Name="${n}">\n${folders.get(n).join('\n')}\n  </Folder>\n`).join('');
  const head = text.slice(0, text.indexOf('<Solution>') + '<Solution>\n'.length);
  const rest = text.replace(re, '');
  const tail = rest.slice(rest.indexOf('<Solution>') + '<Solution>\n'.length);
  return head + body + tail;
}

/** Adds `<PackageVersion Include="id" Version="$(ModeratoVersion)" />` after its family (or at the end); idempotent. */
export function addPackageVersion(props, id) {
  const text = normalizeEol(props);
  if (text.includes(`<PackageVersion Include="${id}" `)) return props;
  const lines = text.split('\n');
  const entry = (l) => /<PackageVersion Include="Moderato\.[^"]+" Version="\$\(ModeratoVersion\)" \/>/.test(l);
  const family = `Moderato.${id.split('.')[1]}`;
  let at = lines.findLastIndex((l) => entry(l) && (l.includes(`"${family}"`) || l.includes(`"${family}.`)));
  if (at < 0) at = lines.findLastIndex(entry);
  const indent = lines[at].match(/^\s*/)[0];
  lines.splice(at + 1, 0, `${indent}<PackageVersion Include="${id}" Version="$(ModeratoVersion)" />`);
  return lines.join('\n');
}
