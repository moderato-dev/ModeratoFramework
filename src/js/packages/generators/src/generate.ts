import { mkdirSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { generateClient } from '@moderato-dev/api/node';
import { generateMessageTypes } from '@moderato-dev/i18n/node';
import { featureTemplate, type FeatureOptions } from './feature.js';

/** Every file of the feature, including the generated API client and message types, so it builds at once. */
export async function renderFeature(
  options: FeatureOptions,
): Promise<{ directory: string; packageName: string; files: Record<string, string> }> {
  const template = featureTemplate(options);
  const openApi = template.files[template.openApiPath];
  const baseLocale = template.files[template.baseLocalePath];
  if (openApi === undefined || baseLocale === undefined)
    throw new Error('The feature template lacks its OpenAPI document or base locale.');
  const client = await generateClient(JSON.parse(openApi) as Record<string, unknown>);
  const messages = generateMessageTypes({
    namespace: template.namespace,
    source: template.baseLocalePath.slice(template.baseLocalePath.lastIndexOf('/') + 1),
    messages: JSON.parse(baseLocale) as Record<string, unknown>,
  });
  return {
    directory: template.directory,
    packageName: template.packageName,
    files: {
      ...template.files,
      ...Object.fromEntries(Object.entries(client).map(([path, content]) => [`src/api/generated/${path}`, content])),
      'src/locales/messages.gen.ts': messages,
    },
  };
}

/** Writes the feature under `parentDirectory`; refuses to overwrite an existing feature. */
export async function writeFeature(
  parentDirectory: string,
  options: FeatureOptions,
  exists: (path: string) => boolean,
): Promise<string> {
  const feature = await renderFeature(options);
  const root = join(parentDirectory, feature.directory);
  if (exists(root)) throw new Error(`${root} already exists.`);
  for (const [path, content] of Object.entries(feature.files)) {
    const target = join(root, path);
    mkdirSync(dirname(target), { recursive: true });
    writeFileSync(target, content);
  }
  return root;
}
