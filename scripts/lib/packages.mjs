// Pure helpers for scripts/new-package.mjs: names, file contents, solution and Sdk.props edits.
import { normalizeEol } from './frontmatter.mjs';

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

// Solution folders mirror the groups of the package overview, in layer order.
export const FOLDERS = ['/Build/', '/Core/', '/Application/', '/Edges/', '/Modules/', '/Testing/', '/Layers/', '/Templates/', '/Other/', '/Solution Items/'];
const CORE = ['Results', 'StronglyTypedValues', 'Domain', 'Contracts', 'Localization'];
const APPLICATION = ['Context', 'MultiTenancy', 'Auditing', 'Jobs', 'Messaging', 'Modularity'];
const EDGES = ['AspNetCore', 'EntityFrameworkCore', 'Http', 'Migrations', 'ServiceDefaults', 'Functions'];

export function solutionFolder(id) {
  const first = id.split('.')[1];
  if (['Sdk', 'Analyzers'].includes(first)) return '/Build/';
  if (CORE.includes(first)) return '/Core/';
  if (APPLICATION.includes(first)) return '/Application/';
  if (EDGES.includes(first)) return '/Edges/';
  if (first === 'Modules') return '/Modules/';
  if (first === 'Testing') return '/Testing/';
  if (first === 'Layer') return '/Layers/';
  if (first === 'Templates') return '/Templates/';
  return '/Other/';
}

export const packagePaths = (id) => ({
  project: `src/dotnet/${id}/${id}.csproj`,
  marker: `src/dotnet/${id}/AssemblyMarker.cs`,
  publicApiShipped: `src/dotnet/${id}/PublicAPI.Shipped.txt`,
  publicApiUnshipped: `src/dotnet/${id}/PublicAPI.Unshipped.txt`,
  testProject: `tests/${id}.Tests/${id}.Tests.csproj`,
  doc: `claude/plugins/moderato-dotnet/skills/packages/references/${id}.md`,
});

const itemGroup = (lines) => (lines.length ? ['  <ItemGroup>', ...lines.map((l) => `    ${l}`), '  </ItemGroup>'] : []);
const propertyGroup = (lines) => (lines.length ? ['  <PropertyGroup>', ...lines.map((l) => `    ${l}`), '  </PropertyGroup>'] : []);
const project = (...groups) => ['<Project Sdk="Microsoft.NET.Sdk">', ...groups.flat(), '</Project>', ''].join('\n');

/** Package project: everything else (framework, strictness, packing, README) comes from src/dotnet/Directory.Build.*. */
export function packageCsproj({ id, analyzer = false, meta = false, refs = [] }) {
  const props = [];
  if (analyzer) props.push('<TargetFramework>netstandard2.0</TargetFramework>', '<IsRoslynComponent>true</IsRoslynComponent>');
  if (meta) props.push(
    '<!-- Meta-package: no code, only dependencies on its parts. -->',
    '<IncludeBuildOutput>false</IncludeBuildOutput>',
    '<NoWarn>$(NoWarn);NU5128</NoWarn>',
  );
  // Meta-packages pass analyzers and generators of their parts through (default would exclude them).
  const privateAssets = meta ? ' PrivateAssets="none"' : '';
  const references = refs.map((r) => `<ProjectReference Include="../${r}/${r}.csproj"${privateAssets} />`);
  return project(propertyGroup(props), itemGroup(references));
}

export const testCsproj = ({ id }) => project(
  propertyGroup(['<IsTestProject>true</IsTestProject>']),
  itemGroup(['<PackageReference Include="xunit.v3" />', `<ProjectReference Include="../../src/dotnet/${id}/${id}.csproj" />`]),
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
