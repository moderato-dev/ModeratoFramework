import { resolve } from 'node:path';
import { normalizePath } from 'vite';
import { exportedNames, findModule } from './exported-names.js';
import { entryOf, findContractPackages, findPackage, type ContractPackage } from './packages.js';

export interface BindingOptions {
  /** Implementations, together one set: packages (`@moderato-dev/ui-tailwind`) and own modules (`./src/ui/index.ts`). */
  combine: readonly string[];
  /** Single components swapped on purpose: contract name → the package or own module that exports it under that name. */
  replace?: Readonly<Record<string, string>>;
  /** Heavy components shown on demand: loaded on first render. */
  lazy?: readonly string[];
}

/** A package or own module that implements contracts. */
export interface Implementation {
  /** As written in the options. */
  source: string;
  /** What generated code imports: the package name, or the absolute path of the own module. */
  specifier: string;
  isOwn: boolean;
  names: string[];
}

export interface BoundContract extends ContractPackage {
  components: { name: string; implementation: Implementation | undefined }[];
}

export interface Binding {
  contracts: BoundContract[];
  sets: Implementation[];
  replaced: { name: string; implementation: Implementation }[];
  /** One message per contract without an implementation. */
  missing: Map<string, string>;
}

const fail = (message: string): never => {
  throw new Error(`moderatoUi: ${message}`);
};

function readImplementation(root: string, source: string): Implementation {
  const isOwn = source.startsWith('.');
  const dir = isOwn ? undefined : findPackage(source, root);
  const file = isOwn ? findModule(resolve(root, source)) : dir && entryOf(dir);
  if (!file) {
    return fail(`'${source}' is not ${isOwn ? 'a file of the app' : 'installed'}.`);
  }
  return {
    source,
    specifier: isOwn ? normalizePath(file) : source,
    isOwn,
    names: exportedNames(file),
  };
}

function missingMessage(name: string, contract: ContractPackage, sets: Implementation[]) {
  const modules = contract.usedBy.filter((user) => !sets.some((set) => set.source === user));
  const needs = modules.map((module) => `'${module}'`).join(', ') || 'The app';
  return `${needs} needs '${name}' of '${contract.name}', but no combined set has it. Add an implementation to moderatoUi({ combine }).`;
}

/** Finds an implementation for every contract the app needs. Throws on a wrong option, not on a missing implementation. */
export function bind(root: string, { combine, replace = {}, lazy = [] }: BindingOptions): Binding {
  const sets = combine.map((source) => readImplementation(root, source));
  const packages = findContractPackages(root).map((contract) => ({
    ...contract,
    names: exportedNames(contract.entry),
  }));
  const known = packages.flatMap(({ names }) => names);
  const unknown = [...Object.keys(replace), ...lazy].find((name) => !known.includes(name));
  if (unknown) {
    fail(`'${unknown}' is no contract of ${packages.map((p) => `'${p.name}'`).join(', ')}.`);
  }
  const twice = known.find((name, index) => known.indexOf(name) !== index);
  if (twice) {
    fail(`two contract packages have a contract '${twice}': one name, one contract.`);
  }

  const replaced = Object.entries(replace).map(([name, source]) => {
    const implementation = readImplementation(root, source);
    return implementation.names.includes(name)
      ? { name, implementation }
      : fail(`'${source}' has no export '${name}'.`);
  });
  const missing = new Map<string, string>();
  const implementationOf = (name: string, contract: ContractPackage) => {
    const replacement = replaced.find((r) => r.name === name);
    if (replacement) {
      return replacement.implementation;
    }
    const [first, second] = sets.filter((set) => set.names.includes(name));
    if (first && second) {
      fail(
        `'${name}' is in two combined sets: '${first.source}' and '${second.source}'. Choose one under replace.`,
      );
    }
    if (!first) {
      missing.set(name, missingMessage(name, contract, sets));
    }
    return first;
  };
  const contracts = packages.map(({ names, ...contract }) => ({
    ...contract,
    components: names.map((name) => ({ name, implementation: implementationOf(name, contract) })),
  }));
  return { contracts, sets, replaced, missing };
}
