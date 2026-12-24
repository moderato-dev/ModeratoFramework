import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { readTree, type GeneratedFiles } from './generated-files.js';
import { loadOrval } from './load-orval.js';
import { withModuleTag, type Json } from './openapi-filter.js';
import { queriesModule } from './queries-module.js';

export interface GenerateClientOptions {
  /** Module that exports `apiFetch`; default the shell's instance (`appFetch`). */
  fetch?: string;
  /** The app orval is also looked for in (after this package; the only place when bundled by `turbo gen`); relative to the working directory; default the working directory. */
  cwd?: string;
}

const fetchFile = (fetch: string | undefined) =>
  fetch === undefined
    ? "export { appFetch as apiFetch } from '@moderato-dev/shell';\n"
    : `export { apiFetch } from '${fetch}';\n`;

// What orval checks the mutator file for while it runs; replaced by {@link fetchFile} afterwards.
const mutatorStub = `export const apiFetch = async <T>(url: string, init?: RequestInit): Promise<T> => {
  void url;
  void init;
  return undefined as T;
};
`;

// orval leaves the `model` folder import and a `.././` segment as they are; NodeNext needs `index.js`.
const withExplicitImports = (content: string): string =>
  content
    .replace(/from '(\.\.?)\/model'/g, "from '$1/model/index.js'")
    .replace(/from '\.\.\/\.\/fetch\.js'/g, "from '../fetch.js'");

/** Module name in kebab-case (the folder and `<scope>/api/<module>`) → its OpenAPI document. */
export type ModuleDocuments = Record<string, Json>;

/**
 * Generates each module from its own document: a folder with its functions, query and mutation options and `model/`,
 * so two modules may use one model name; and `fetch.ts`, which they share.
 */
export async function generateClient(
  documents: ModuleDocuments,
  options: GenerateClientOptions = {},
): Promise<GeneratedFiles> {
  const { generate } = await loadOrval(options.cwd ?? process.cwd());
  const files: GeneratedFiles = { 'fetch.ts': fetchFile(options.fetch) };
  // One at a time: a run silences the console and restores it.
  for (const [module, document] of Object.entries(documents)) {
    Object.assign(files, await generateModule(generate, module, document));
  }
  return files;
}

type Generate = Awaited<ReturnType<typeof loadOrval>>['generate'];

// Runs orval in a temp folder.
async function generateModule(
  generate: Generate,
  module: string,
  document: Json,
): Promise<GeneratedFiles> {
  const work = mkdtempSync(join(tmpdir(), 'moderato-api-'));
  const log = console.log;
  try {
    const input = join(work, 'openapi.json');
    const out = join(work, 'generated');
    mkdirSync(out, { recursive: true });
    writeFileSync(input, JSON.stringify(withModuleTag(document, module)));
    writeFileSync(join(out, 'fetch.ts'), mutatorStub);
    console.log = () => undefined;
    await generate(
      {
        input: { target: input },
        output: {
          target: join(out, 'api.ts'),
          schemas: join(out, module, 'model'),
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
    const files: GeneratedFiles = Object.fromEntries(
      Object.entries(readTree(out))
        .filter(([path]) => path.startsWith(`${module}/`))
        .map(([path, content]) => [path, withExplicitImports(content)]),
    );
    const functions = files[`${module}/${module}.ts`];
    // No operations yet: nothing to import (#202).
    if (functions === undefined) {
      return {};
    }
    files[`${module}/queries.ts`] = queriesModule(module, functions);
    // Without models the model index has no export: TypeScript refuses to re-export it.
    files[`${module}/index.ts`] = [
      `${module}/${module}.ts`,
      `${module}/queries.ts`,
      `${module}/model/index.ts`,
    ]
      .filter((path) => files[path]?.includes('export '))
      .map((path) => `export * from './${path.slice(module.length + 1, -'.ts'.length)}.js';\n`)
      .join('');
    for (const [path, content] of Object.entries(files)) {
      const bare = [...content.matchAll(/^(?:import|export|\})[^'\n]*from '(\.\.?\/[^']*)'/gm)]
        .map((m) => m[1])
        .find((s) => !s?.endsWith('.js'));
      if (bare !== undefined) {
        throw new Error(
          `moderato-api: ${path} imports '${bare}' without .js: the orval output format changed, update withExplicitImports.`,
        );
      }
    }
    return files;
  } finally {
    console.log = log;
    rmSync(work, { recursive: true, force: true });
  }
}
