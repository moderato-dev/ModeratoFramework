import { createRequire } from 'node:module';
import { join, resolve } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import type { generate as OrvalGenerate } from 'orval';

/**
 * `turbo gen` bundles the generator config into CommonJS, where `import.meta.url` is empty and an `import()` becomes a
 * `require`. orval bundled or required that way fails (`createRequire(import.meta.url)`), so there it must load through
 * a real `import()` that no bundler touches, from the app that installs it.
 */
const bundled = (import.meta.url as string | undefined) === undefined;
const nativeImport: (specifier: string) => Promise<unknown> = bundled
  ? // eslint-disable-next-line @typescript-eslint/no-implied-eval -- the only way to keep `import()` native inside a CommonJS bundle (fails under --disallow-code-generation-from-strings)
    (new Function('specifier', 'return import(specifier)') as (
      specifier: string,
    ) => Promise<unknown>)
  : (specifier) => import(/* @vite-ignore */ specifier);

/** orval is a peer dependency of `@moderato-dev/api`, installed only by the apps that generate: found next to this package, or (bundled, or a `--cwd` app) from `directory`. */
export async function loadOrval(directory: string): Promise<{ generate: typeof OrvalGenerate }> {
  const searched = [
    ...(bundled ? [] : [import.meta.url]),
    join(resolve(directory), 'package.json'),
  ];
  let path: string | undefined;
  for (const from of searched) {
    try {
      path = createRequire(from).resolve('orval');
      break;
    } catch (error) {
      if ((error as { code?: string }).code !== 'MODULE_NOT_FOUND') {
        throw error;
      }
    }
  }
  if (path === undefined) {
    throw new Error(
      `orval is not installed (looked from ${searched.map((f) => (f.startsWith('file:') ? fileURLToPath(f) : f)).join(' and ')}): add it to devDependencies (exact version of @moderato-dev/api, pnpm add -D orval).`,
    );
  }
  return (await nativeImport(pathToFileURL(path).href)) as { generate: typeof OrvalGenerate };
}
