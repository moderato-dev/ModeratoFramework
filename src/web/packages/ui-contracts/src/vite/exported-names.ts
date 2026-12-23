import { existsSync, readFileSync, statSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { parseSync } from 'vite';
import { entryOf, findPackage } from './packages.js';

const isFile = (path: string) => existsSync(path) && statSync(path).isFile();

/** The file behind a module path as TypeScript writes it: `./Map.js` or `./Map` may be `Map.tsx`. */
export function findModule(path: string): string | undefined {
  const base = path.replace(/\.jsx?$/, '');
  return [path, `${base}.ts`, `${base}.tsx`, `${path}/index.ts`].find(isFile);
}

const resolveFrom = (importer: string, source: string) => {
  if (source.startsWith('.')) {
    return findModule(resolve(dirname(importer), source));
  }
  const dir = findPackage(source, dirname(importer));
  return dir && entryOf(dir);
};

/** The names a module exports as values, `export *` included; read, not run. */
export function exportedNames(file: string): string[] {
  const { module, errors } = parseSync(file, readFileSync(file, 'utf8'));
  if (errors[0]) {
    throw new Error(`moderatoUi: ${file} does not parse: ${errors[0].message}`);
  }
  return module.staticExports
    .flatMap((statement) => statement.entries)
    .filter((entry) => !entry.isType)
    .flatMap(({ exportName, importName, moduleRequest }) => {
      if (importName.kind === 'AllButDefault' && moduleRequest) {
        const target = resolveFrom(file, moduleRequest.value);
        return target ? exportedNames(target) : [];
      }
      return exportName.name ?? [];
    });
}
