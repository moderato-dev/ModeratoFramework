import { mkdirSync, writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { dirname, join } from 'node:path';
import { pathToFileURL } from 'node:url';
import { generateMessageTypes } from '@moderato-dev/i18n/node';
import { featureTemplate, type FeatureOptions } from './feature/index.js';

/** Every file of the feature, including its message types. Its API calls come from the app's client (`<scope>/api/<module>`). */
export async function renderFeature(
  options: FeatureOptions,
): Promise<{ directory: string; packageName: string; files: Record<string, string> }> {
  const template = featureTemplate(options);
  const baseLocale = template.files[template.baseLocalePath];
  if (baseLocale === undefined) {
    throw new Error('The feature template lacks its base locale.');
  }
  const messages = generateMessageTypes({
    namespace: template.namespace,
    source: template.baseLocalePath.slice(template.baseLocalePath.lastIndexOf('/') + 1),
    messages: JSON.parse(baseLocale) as Record<string, unknown>,
  });
  return Promise.resolve({
    directory: template.directory,
    packageName: template.packageName,
    files: { ...template.files, 'src/locales/messages.gen.ts': messages },
  });
}

/** Writes the feature under `parentDirectory`; refuses to overwrite an existing feature. */
export async function writeFeature(
  parentDirectory: string,
  options: FeatureOptions,
  exists: (path: string) => boolean,
): Promise<string> {
  const { directory: name } = featureTemplate(options);
  const root = join(parentDirectory, name);
  if (exists(root)) {
    throw new Error(`${root} already exists.`);
  }
  const feature = await renderFeature(options);
  const format = await appFormatter(parentDirectory);
  for (const [path, content] of Object.entries(feature.files)) {
    const target = join(root, path);
    mkdirSync(dirname(target), { recursive: true });
    writeFileSync(target, await format(target, content));
  }
  return root;
}

type Formatter = (file: string, content: string) => Promise<string>;

interface Prettier {
  format(source: string, options: Record<string, unknown>): Promise<string>;
  resolveConfig(file: string): Promise<Record<string, unknown> | null>;
}

const formattable = /\.(ts|tsx|js|mjs|json|css|md)$/;

// The app's own Prettier and config, so the feature passes `pnpm format:check` whatever its name.
// Resolved at run time: `turbo gen` bundles this file, and an app without Prettier keeps the raw output.
async function appFormatter(directory: string): Promise<Formatter> {
  let entry: string;
  try {
    entry = createRequire(join(directory, 'package.json')).resolve('prettier');
  } catch {
    return (_, content) => Promise.resolve(content);
  }
  // Bundled into CommonJS, the import yields the CommonJS module under `default`.
  const loaded = (await import(pathToFileURL(entry).href)) as Partial<Prettier> & {
    default?: Prettier;
  };
  const prettier =
    typeof loaded.resolveConfig === 'function' ? (loaded as Prettier) : loaded.default;
  if (!prettier) {
    return (_, content) => Promise.resolve(content);
  }
  return async (file, content) => {
    if (!formattable.test(file) || file.endsWith('.gen.ts')) {
      return content;
    }
    const config = await prettier.resolveConfig(file);
    return prettier.format(content, { ...config, filepath: file });
  };
}
