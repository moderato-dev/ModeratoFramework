import { mkdirSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { generateClient, starterMarker } from '@moderato-dev/api/node';
import { generateMessageTypes } from '@moderato-dev/i18n/node';
import { featureTemplate, type FeatureOptions } from './feature.js';

/** Every file of the feature, including the generated API client and message types, so it builds at once. */
export async function renderFeature(
  options: FeatureOptions,
): Promise<{ directory: string; packageName: string; files: Record<string, string> }> {
  const template = featureTemplate(options);
  const baseLocale = template.files[template.baseLocalePath];
  if (baseLocale === undefined) throw new Error('The feature template lacks its base locale.');
  // The starter client stands in for the module's operations until the host document has them (`pnpm generate`).
  const client = await generateClient(JSON.parse(template.starterOpenApi) as Record<string, unknown>, {
    tags: [template.tag],
  });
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
      ...Object.fromEntries(
        Object.entries(client).map(([path, content]) => [
          `src/api/generated/${path}`,
          path === 'index.ts'
            ? `${starterMarker}: stands in for the module's operations until \`pnpm generate\` finds them in the host document\n${content}`
            : content,
        ]),
      ),
      'src/locales/messages.gen.ts': messages,
      '.gitattributes': 'src/api/generated/** linguist-generated\n',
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
