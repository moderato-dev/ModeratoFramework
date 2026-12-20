import { mkdirSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { generateMessageTypes } from '@moderato-dev/i18n/node';
import { featureTemplate, type FeatureOptions } from './feature/index.js';

/** Every file of the feature, including its message types. Its API calls come from the app's client (`<scope>/api/<module>`). */
export async function renderFeature(
  options: FeatureOptions,
): Promise<{ directory: string; packageName: string; files: Record<string, string> }> {
  const template = featureTemplate(options);
  const baseLocale = template.files[template.baseLocalePath];
  if (baseLocale === undefined) throw new Error('The feature template lacks its base locale.');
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
  if (exists(root)) throw new Error(`${root} already exists.`);
  const feature = await renderFeature(options);
  for (const [path, content] of Object.entries(feature.files)) {
    const target = join(root, path);
    mkdirSync(dirname(target), { recursive: true });
    writeFileSync(target, content);
  }
  return root;
}
