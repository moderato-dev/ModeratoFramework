import { existsSync, readdirSync } from 'node:fs';
import { join } from 'node:path';

/**
 * Relative POSIX paths of the package.json of every workspace package (pnpm-workspace.yaml): packages, features and the playground
 * under src/web, and the frontend of a framework module in its module folder (ADR-0012).
 */
export function jsManifests(root) {
  const web = join(root, 'src', 'web');
  const manifests = [];
  for (const group of ['packages', 'features']) {
    const base = join(web, group);
    if (!existsSync(base)) continue;
    for (const entry of readdirSync(base, { withFileTypes: true }))
      if (entry.isDirectory() && existsSync(join(base, entry.name, 'package.json'))) manifests.push(`src/web/${group}/${entry.name}/package.json`);
  }
  if (existsSync(join(web, 'playground', 'package.json'))) manifests.push('src/web/playground/package.json');
  const modules = join(root, 'src', 'dotnet', 'Modules');
  if (existsSync(modules))
    for (const module of readdirSync(modules)) if (existsSync(join(modules, module, 'web', 'package.json'))) manifests.push(`src/dotnet/Modules/${module}/web/package.json`);
  return manifests;
}

/** Sets the top-level `"version"` of a package.json text without reformatting the rest. */
export const withManifestVersion = (text, version) => text.replace(/^(\s*"version":\s*")[^"]*(")/m, `$1${version}$2`);

/** The publishable `@moderato-dev/*` packages of the workspace: `{ name, version, dir }` (dir relative, POSIX), sorted by name. */
export function moderatoPackages(root, readJson) {
  return jsManifests(root)
    .map((manifest) => ({ manifest, json: readJson(manifest) }))
    .filter(({ json }) => json.name?.startsWith('@moderato-dev/') && json.private !== true)
    .map(({ manifest, json }) => ({ name: json.name, version: json.version, dir: manifest.replace(/\/package\.json$/, '') }))
    .sort((a, b) => a.name.localeCompare(b.name));
}

/** File name `pnpm pack` gives a package: `@moderato-dev/ui-tailwind` 0.1.0 -> `moderato-dev-ui-tailwind-0.1.0.tgz`. */
export const tarballName = (name, version) => `${name.replace(/^@/, '').replace('/', '-')}-${version}.tgz`;
