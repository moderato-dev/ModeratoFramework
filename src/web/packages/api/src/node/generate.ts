import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { readTree, type GeneratedFiles } from './generated-files.js';
import { loadOrval } from './load-orval.js';
import type { Json } from './openapi-filter.js';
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
 * Runs orval (fetch client, one function per operationId, `apiFetch` as the mutator) on the OpenAPI document
 * and returns the files: per module (tag) `<module>/<module>.ts` (the functions), `<module>/queries.ts` (query and mutation options)
 * and `<module>/index.ts`; the shared `model/`, `index.ts` and the two-line `fetch.ts`. Writes nothing outside a temp folder.
 */
export async function generateClient(
  document: Json,
  options: GenerateClientOptions = {},
): Promise<GeneratedFiles> {
  const { generate } = await loadOrval(options.cwd ?? process.cwd());
  const work = mkdtempSync(join(tmpdir(), 'moderato-api-'));
  const log = console.log;
  try {
    const input = join(work, 'openapi.json');
    const out = join(work, 'generated');
    mkdirSync(out, { recursive: true });
    writeFileSync(input, JSON.stringify(document));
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
    const files: GeneratedFiles = Object.fromEntries(
      Object.entries(raw).map(([path, content]) => [path, withExplicitImports(content)]),
    );
    for (const [path, content] of Object.entries(files)) {
      const module = /^([^/]+)\/\1\.ts$/.exec(path)?.[1];
      if (module === undefined || module === 'model') {
        continue;
      }
      files[`${module}/queries.ts`] = queriesModule(module, content);
      files[`${module}/index.ts`] =
        `export * from './${module}.js';\nexport * from './queries.js';\n`;
    }
    // An app without modules yet has an empty model index and nothing to rewrite (#202): check the result, not the rewrite.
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
