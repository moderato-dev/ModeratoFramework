import { existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import type { generate as OrvalGenerate } from 'orval';

export interface GenerateClientOptions {
  /** Keep only the operations that have one of these tags (until #85 splits the host document per module). */
  tags?: readonly string[];
  /** Module that exports `apiFetch`; default the shell's instance (`appFetch`). */
  fetch?: string;
  /** The app orval is also looked for in (after this package; the only place when bundled by `turbo gen`); relative to the working directory; default the working directory. */
  cwd?: string;
}

type Json = Record<string, unknown>;

/** Relative path (forward slashes) → content of every generated file. */
export type GeneratedFiles = Record<string, string>;

const isObject = (value: unknown): value is Json =>
  typeof value === 'object' && value !== null && !Array.isArray(value);

const standardMethods = ['get', 'put', 'post', 'delete', 'options', 'head', 'patch', 'trace', 'query'];

/** The document with only the operations tagged with one of `tags` (paths left without an operation are dropped). */
export function filterByTags(document: Json, tags: readonly string[]): Json {
  if (!isObject(document.paths)) return document;
  const wanted = new Set(tags);
  const keep = (operation: unknown) =>
    isObject(operation) && Array.isArray(operation.tags) && operation.tags.some((t) => wanted.has(String(t)));
  const paths: Json = {};
  for (const [path, item] of Object.entries(document.paths)) {
    if (!isObject(item)) continue;
    const kept: Json = {};
    for (const [key, value] of Object.entries(item)) {
      if (!standardMethods.includes(key) || keep(value)) kept[key] = value;
    }
    if (standardMethods.some((m) => m in kept)) paths[path] = kept;
  }
  return pruneComponents({ ...document, paths });
}

/** Whether any operation of the document carries one of `tags`. */
export const hasTaggedOperations = (document: Json, tags: readonly string[]): boolean => {
  const { paths } = filterByTags(document, tags);
  return isObject(paths) && Object.keys(paths).length > 0;
};

/** `#/components/<kind>/<name>` → `<kind>/<name>` with the JSON pointer escapes resolved (percent-decoding first, then `~1`, `~0`: RFC 6901). */
function componentKey(ref: string): string | undefined {
  if (!ref.startsWith('#/components/')) return undefined;
  try {
    return ref
      .slice('#/components/'.length)
      .split('/')
      .map((part) => decodeURIComponent(part).replace(/~1/g, '/').replace(/~0/g, '~'))
      .join('\u0000');
  } catch {
    return undefined;
  }
}

/** Drops the component schemas, parameters and responses no operation references (transitively): a module's model holds only its own types. */
function pruneComponents(document: Json): Json {
  if (!isObject(document.components)) return document;
  const components = document.components;
  const used = new Set<string>();
  const use = (ref: string): void => {
    // A reference into a component (`Foo/properties/x`) uses the component itself.
    const key = componentKey(ref)?.split('\u0000').slice(0, 2).join('\u0000');
    if (key === undefined || used.has(key)) return;
    used.add(key);
    const [kind, name] = key.split('\u0000');
    const group = kind === undefined ? undefined : components[kind];
    if (name !== undefined && isObject(group)) visit(group[name]);
  };
  const visit = (node: unknown): void => {
    if (Array.isArray(node)) node.forEach(visit);
    else if (isObject(node)) {
      for (const [key, value] of Object.entries(node)) {
        if (key === '$ref' && typeof value === 'string') use(value);
        // A discriminator maps values to schemas by `$ref` or by bare schema name.
        else if (key === 'mapping' && isObject(value))
          for (const target of Object.values(value))
            if (typeof target === 'string') use(target.startsWith('#') ? target : `#/components/schemas/${target}`);
        visit(value);
      }
    }
  };
  visit(document.paths);
  visit(document.webhooks);
  const pruned: Json = {};
  for (const [kind, entries] of Object.entries(components)) {
    if (kind === 'securitySchemes' || !isObject(entries)) pruned[kind] = entries;
    else
      pruned[kind] = Object.fromEntries(Object.entries(entries).filter(([name]) => used.has(`${kind}\u0000${name}`)));
  }
  return { ...document, components: pruned };
}

/** Written first in the starter client a new feature is generated with; `check` tolerates a missing module while it is there. */
export const starterMarker = '// moderato-api:starter';

/** The generator's starter client is still there (the backend module has not been built yet). */
export function holdsStarter(directory: string): boolean {
  try {
    return readFileSync(join(directory, 'index.ts'), 'utf8').startsWith(starterMarker);
  } catch {
    return false;
  }
}

const fetchFile = (fetch: string | undefined) =>
  fetch === undefined
    ? "export { appFetch as apiFetch } from '@moderato-dev/shell';\n"
    : `export { apiFetch } from '${fetch}';\n`;

/** What orval checks the mutator file for while it runs; replaced by {@link fetchFile} afterwards. */
const mutatorStub = `export const apiFetch = async <T>(url: string, init?: RequestInit): Promise<T> => {
  void url;
  void init;
  return undefined as T;
};
`;

/** orval leaves the `model` folder import and a `.././` segment as they are; NodeNext needs `index.js`. */
const withExplicitImports = (content: string): string =>
  content
    .replace(/from '(\.\.?)\/model'/g, "from '$1/model/index.js'")
    .replace(/from '\.\.\/\.\/fetch\.js'/g, "from '../fetch.js'");

/**
 * `turbo gen` bundles the generator config into CommonJS, where `import.meta.url` is empty and an `import()` becomes a
 * `require`. orval bundled or required that way fails (`createRequire(import.meta.url)`), so there it must load through
 * a real `import()` that no bundler touches, from the app that installs it.
 */
const bundled = (import.meta.url as string | undefined) === undefined;
const nativeImport: (specifier: string) => Promise<unknown> = bundled
  ? // eslint-disable-next-line @typescript-eslint/no-implied-eval -- the only way to keep `import()` native inside a CommonJS bundle (fails under --disallow-code-generation-from-strings)
    (new Function('specifier', 'return import(specifier)') as (specifier: string) => Promise<unknown>)
  : (specifier) => import(/* @vite-ignore */ specifier);

/** orval is a peer dependency of `@moderato-dev/api`, installed only by the apps that generate: found next to this package, or (bundled, or a `--cwd` app) from `directory`. */
async function loadOrval(directory: string): Promise<{ generate: typeof OrvalGenerate }> {
  const searched = [...(bundled ? [] : [import.meta.url]), join(resolve(directory), 'package.json')];
  let path: string | undefined;
  for (const from of searched) {
    try {
      path = createRequire(from).resolve('orval');
      break;
    } catch (error) {
      if ((error as { code?: string }).code !== 'MODULE_NOT_FOUND') throw error;
    }
  }
  if (path === undefined)
    throw new Error(
      `orval is not installed (looked from ${searched.map((f) => (f.startsWith('file:') ? fileURLToPath(f) : f)).join(' and ')}): add it to devDependencies (exact version of @moderato-dev/api, pnpm add -D orval).`,
    );
  return (await nativeImport(pathToFileURL(path).href)) as { generate: typeof OrvalGenerate };
}

function readTree(root: string, directory = root, into: GeneratedFiles = {}): GeneratedFiles {
  for (const entry of readdirSync(directory, { withFileTypes: true })) {
    const path = join(directory, entry.name);
    if (entry.isDirectory()) readTree(root, path, into);
    else into[path.slice(root.length + 1).replace(/\\/g, '/')] = readFileSync(path, 'utf8').replace(/\r\n/g, '\n');
  }
  return into;
}

/**
 * Runs orval (fetch client, one function per operationId, `apiFetch` as the mutator) on the OpenAPI document
 * and returns the files: `<tag>/<tag>.ts`, `model/`, `index.ts` and the two-line `fetch.ts`. Writes nothing outside a temp folder.
 */
export async function generateClient(document: Json, options: GenerateClientOptions = {}): Promise<GeneratedFiles> {
  const { generate } = await loadOrval(options.cwd ?? process.cwd());
  const work = mkdtempSync(join(tmpdir(), 'moderato-api-'));
  const log = console.log;
  try {
    const input = join(work, 'openapi.json');
    const out = join(work, 'generated');
    mkdirSync(out, { recursive: true });
    writeFileSync(input, JSON.stringify(options.tags?.length ? filterByTags(document, options.tags) : document));
    writeFileSync(join(out, 'fetch.ts'), mutatorStub);
    console.log = () => undefined;
    await generate(
      {
        input: { target: input },
        output: {
          target: join(out, 'api.ts'),
          schemas: join(out, 'model'),
          mode: 'tags-split',
          client: 'fetch',
          clean: false,
          // A path parameter is data, not URL structure: `getX('a/b')` must not reach another endpoint.
          urlEncodeParameters: true,
          // Relative imports with a `.js` extension: valid under NodeNext and Bundler alike.
          tsconfig: { compilerOptions: { module: 'nodenext', moduleResolution: 'nodenext' } },
          override: {
            fetch: { includeHttpResponseReturnType: false },
            mutator: { path: join(out, 'fetch.ts'), name: 'apiFetch' },
          },
        },
      },
      work,
    );
    console.log = log;
    writeFileSync(join(out, 'fetch.ts'), fetchFile(options.fetch));
    const raw = readTree(out);
    const files = Object.fromEntries(
      Object.entries(raw).map(([path, content]) => [path, withExplicitImports(content)]),
    );
    // An app without modules yet has an empty model index and nothing to rewrite (#202): check the result, not the rewrite.
    for (const [path, content] of Object.entries(files)) {
      const bare = [...content.matchAll(/^(?:import|export|\})[^'\n]*from '(\.\.?\/[^']*)'/gm)]
        .map((m) => m[1])
        .find((s) => !s?.endsWith('.js'));
      if (bare !== undefined)
        throw new Error(
          `moderato-api: ${path} imports '${bare}' without .js: the orval output format changed, update withExplicitImports.`,
        );
    }
    return files;
  } finally {
    console.log = log;
    rmSync(work, { recursive: true, force: true });
  }
}

/** The files whose content differs from what is on disk in `directory` (missing, changed or no longer generated). */
export function changedFiles(directory: string, files: GeneratedFiles): string[] {
  let existing: GeneratedFiles = {};
  try {
    existing = readTree(directory);
  } catch {
    // no folder yet: everything is missing
  }
  return [...new Set([...Object.keys(files), ...Object.keys(existing)])]
    .filter((path) => files[path] !== existing[path])
    .sort();
}

/** Replaces the generated folder with `files`; refuses a folder that holds anything but a previous generation (`fetch.ts` is its marker). */
export function writeClient(directory: string, files: GeneratedFiles): void {
  if (existsSync(directory) && readdirSync(directory).length > 0 && !existsSync(join(directory, 'fetch.ts')))
    throw new Error(
      `${directory} is not a generated folder (no fetch.ts): refusing to replace it. Choose another --output.`,
    );
  rmSync(directory, { recursive: true, force: true });
  for (const [path, content] of Object.entries(files)) {
    const target = join(directory, path);
    mkdirSync(dirname(target), { recursive: true });
    writeFileSync(target, content);
  }
}
