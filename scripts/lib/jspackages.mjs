import { existsSync, readdirSync } from 'node:fs';
import { join } from 'node:path';

/** Relative POSIX paths of the package.json of every package, feature and app under src/js (the pnpm workspace). */
export function jsManifests(root) {
  const manifests = [];
  for (const group of ['packages', 'features', 'apps']) {
    const base = join(root, 'src', 'js', group);
    if (!existsSync(base)) continue;
    for (const entry of readdirSync(base, { withFileTypes: true }))
      if (entry.isDirectory() && existsSync(join(base, entry.name, 'package.json'))) manifests.push(`src/js/${group}/${entry.name}/package.json`);
  }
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
