import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { normalizePath, type Plugin, type UserConfig } from 'vite';
import { bind, type Binding, type BindingOptions } from './binding.js';
import { componentsModule, lazyModule, lazyPrefix, typesFile } from './generated-code.js';
import { findContractPackages, findPackage, type ContractPackage } from './packages.js';

export interface ModeratoUiOptions extends BindingOptions {
  /** The written file with which `tsc` checks the binding. Default `src/ui.gen.ts`; `false`: none (not an app). */
  typesFile?: string | false;
}

const componentsPrefix = '\0moderato-ui:';

// Vitest reads `test` from the Vite config; this package does not depend on it.
type Config = UserConfig & { test: { server: { deps: { inline: string[] } } } };

// The components of installed sets in chunks of their own, per group of pages that use them: a page chunk is page code only.
function componentChunks(sources: string[], appRoot: string, user: UserConfig): UserConfig {
  const output = user.build?.rolldownOptions?.output;
  if (Array.isArray(output) || output?.codeSplitting === false) {
    return {};
  }
  const folders = sources.flatMap((source) => {
    const dir = source.startsWith('.') ? undefined : findPackage(source, appRoot);
    return dir ? [`${normalizePath(dir)}/`] : [];
  });
  const test = (id: string) => folders.some((folder) => normalizePath(id).startsWith(folder));
  const groups = [{ name: 'ui', test, entriesAware: true }];
  // Rolldown names such a chunk after every page that uses it: too long for a file name in a large app.
  const assets = user.build?.assetsDir ?? 'assets';
  const chunkFileNames =
    output?.chunkFileNames ??
    (({ name }: { name: string }) =>
      `${assets}/${name.startsWith('ui~') ? 'ui' : '[name]'}-[hash].js`);
  return {
    build: { rolldownOptions: { output: { codeSplitting: { groups }, chunkFileNames } } },
  };
}

// Contract packages and all their users go through Vite: Node would load the unbound components and a second React context.
// The sets are often development dependencies of a feature, so they are looked up on their own.
function inlinedPackages(sources: string[], appRoot: string, contracts: ContractPackage[]) {
  const sets = sources.filter((source) => !source.startsWith('.'));
  const ofSets = sets.flatMap((source) => {
    const dir = findPackage(source, appRoot);
    return dir ? findContractPackages(dir) : [];
  });
  return [
    ...new Set([...sets, ...[...contracts, ...ofSets].flatMap((c) => [c.name, ...c.usedBy])]),
  ];
}

/**
 * Binds the UI contracts at build time: `<contract package>/components` becomes the components of the combined sets.
 * A contract without an implementation stops a build; in development only that component shows the error.
 */
export function moderatoUi(options: ModeratoUiOptions): Plugin {
  const lazy = options.lazy ?? [];
  let root = '';
  let binding: Binding;
  let isPreview = false;

  const writeTypes = (): boolean => {
    const file = resolve(root, options.typesFile || 'src/ui.gen.ts');
    const text = typesFile(file, binding);
    if (existsSync(file) && readFileSync(file, 'utf8') === text) {
      return false;
    }
    mkdirSync(dirname(file), { recursive: true });
    writeFileSync(file, text);
    return true;
  };

  return {
    name: 'moderato-ui',
    enforce: 'pre',
    config(user, env): Config {
      isPreview = env.isPreview ?? false;
      const appRoot = resolve(user.root ?? '.');
      const contracts = findContractPackages(appRoot);
      const sources = [...options.combine, ...Object.values(options.replace ?? {})];
      const inlined = inlinedPackages(sources, appRoot, contracts);
      const installed = [...options.combine, ...contracts.map((c) => c.name)].filter(
        (name) => !name.startsWith('.') && findPackage(name, appRoot)?.includes('node_modules'),
      );
      // pnpm may install a contract package once per set of peers; React contexts need a single copy.
      const dedupe = contracts.map((c) => c.name).filter((name) => findPackage(name, appRoot));
      return {
        ...componentChunks(sources, appRoot, user),
        resolve: { dedupe },
        optimizeDeps: {
          exclude: contracts.map((c) => `${c.name}/components`),
          include: installed,
        },
        ssr: { noExternal: inlined },
        test: { server: { deps: { inline: inlined } } },
      };
    },
    configResolved(config) {
      if (isPreview) {
        return;
      }
      root = config.root;
      binding = bind(root, options);
      const isBuild = config.command === 'build';
      const isOutdated = options.typesFile !== false && !process.env.VITEST && writeTypes();
      const messages = [...binding.missing.values()];
      if (isBuild && messages.length > 0) {
        throw new Error(`moderatoUi: ${messages.join('\n')}`);
      }
      if (isBuild && isOutdated) {
        throw new Error(
          `moderatoUi: ${options.typesFile || 'src/ui.gen.ts'} was out of date and is rewritten: build again and commit the file.`,
        );
      }
      for (const message of messages) {
        config.logger.warn(`moderatoUi: ${message}`);
      }
    },
    configureServer(server) {
      const names = (from: Binding) => JSON.stringify(from.sets.map((set) => set.names));
      server.watcher.on('change', () => {
        if (!binding.sets.some((set) => set.isOwn)) {
          return;
        }
        const before = names(binding);
        try {
          binding = bind(root, options);
        } catch {
          return; // half-typed code: Vite shows its own error
        }
        if (names(binding) !== before) {
          void server.restart();
        }
      });
    },
    resolveId(source, importer) {
      if (source.startsWith(lazyPrefix)) {
        return `\0${source}`;
      }
      // The stories of a contract package import the components by path, not by package name.
      const path = source.startsWith('.') && importer ? resolve(dirname(importer), source) : '';
      const contract = binding.contracts.find(
        (c) => source === `${c.name}/components` || path === c.entry,
      );
      return contract && componentsPrefix + contract.name;
    },
    load(id) {
      if (id.startsWith(`\0${lazyPrefix}`)) {
        return lazyModule(id.slice(lazyPrefix.length + 1), binding);
      }
      const contract = binding.contracts.find((c) => id === componentsPrefix + c.name);
      return (
        contract && { code: componentsModule(contract, binding, lazy), moduleSideEffects: false }
      );
    },
  };
}
