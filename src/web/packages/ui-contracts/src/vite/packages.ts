import { existsSync, readFileSync, realpathSync } from 'node:fs';
import { dirname, join } from 'node:path';

type ExportTarget = string | { default?: string; import?: string };

export interface PackageManifest {
  name: string;
  /** `moderato.uiContracts`: the package holds component contracts, bound under its `./components` export. */
  moderato?: { uiContracts?: boolean };
  main?: string;
  exports?: string | Record<string, ExportTarget>;
  dependencies?: Record<string, string>;
  peerDependencies?: Record<string, string>;
}

export interface ContractPackage {
  name: string;
  /** The shipped `./components` entry; its exports are the contracts. */
  entry: string;
  /** The packages that depend on it. */
  usedBy: string[];
}

export const readManifest = (dir: string) =>
  JSON.parse(readFileSync(join(dir, 'package.json'), 'utf8')) as PackageManifest;

/** The folder of an installed package, seen from `from` (Node's lookup). */
export function findPackage(name: string, from: string): string | undefined {
  const dir = join(from, 'node_modules', name);
  if (existsSync(join(dir, 'package.json'))) {
    return realpathSync(dir);
  }
  const parent = dirname(from);
  return parent === from ? undefined : findPackage(name, parent);
}

export function entryOf(dir: string, subpath: '.' | './components' = '.'): string | undefined {
  const { exports, main } = readManifest(dir);
  const target = typeof exports === 'object' ? exports[subpath] : exports;
  const file = typeof target === 'object' ? (target.import ?? target.default) : target;
  return file || subpath === '.' ? join(dir, file ?? main ?? 'index.js') : undefined;
}

/** The contract packages that the app or one of its (indirect) dependencies depends on. */
export function findContractPackages(root: string): ContractPackage[] {
  const found = new Map<string, ContractPackage>();
  const visited = new Set<string>();
  const visit = (dir: string) => {
    if (visited.has(dir)) {
      return;
    }
    visited.add(dir);
    const { name: user, dependencies, peerDependencies } = readManifest(dir);
    for (const name of Object.keys({ ...dependencies, ...peerDependencies })) {
      const packageDir = findPackage(name, dir);
      if (!packageDir) {
        continue;
      }
      const entry = readManifest(packageDir).moderato?.uiContracts
        ? entryOf(packageDir, './components')
        : undefined;
      if (entry) {
        const contract = found.get(name) ?? { name, entry, usedBy: [] };
        contract.usedBy.push(user);
        found.set(name, contract);
      }
      visit(packageDir);
    }
  };
  visit(realpathSync(root));
  return [...found.values()].sort((a, b) => a.name.localeCompare(b.name));
}
