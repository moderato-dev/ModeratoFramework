import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { generateClient, hasTaggedOperations, starterMarker } from '@moderato-dev/api/node';
import { generateMessageTypes } from '@moderato-dev/i18n/node';
import { featureTemplate, hostDocument, type FeatureOptions } from './feature/index.js';

/** Every file of the feature, including the generated API client and message types, so it builds at once. */
export async function renderFeature(
  options: FeatureOptions,
  /** The host's OpenAPI document, when it is there: a module it already holds is generated from it, exactly as `moderato-api generate` would, so `check` sees no drift. */
  host?: Record<string, unknown>,
): Promise<{ directory: string; packageName: string; files: Record<string, string> }> {
  const template = featureTemplate(options);
  const baseLocale = template.files[template.baseLocalePath];
  if (baseLocale === undefined) throw new Error('The feature template lacks its base locale.');
  // The starter client stands in for the module's operations until the host document has them (`pnpm generate`).
  const fromHost = host !== undefined && hasTaggedOperations(host, [template.tag]);
  const client = await generateClient(
    fromHost ? host : (JSON.parse(template.starterOpenApi) as Record<string, unknown>),
    {
      tags: [template.tag],
    },
  );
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
          path === 'index.ts' && !fromHost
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
  const { directory: name } = featureTemplate(options);
  const root = join(parentDirectory, name);
  if (exists(root)) throw new Error(`${root} already exists.`);
  const hostPath = resolve(root, hostDocument(options));
  let feature;
  if (exists(hostPath)) {
    try {
      feature = await renderFeature(options, JSON.parse(readFileSync(hostPath, 'utf8')) as Record<string, unknown>);
    } catch (error) {
      throw new Error(
        `The host OpenAPI document ${hostPath} cannot be used (${String(error)}): rebuild the host (dotnet build) and retry.`,
        { cause: error },
      );
    }
  } else feature = await renderFeature(options);
  for (const [path, content] of Object.entries(feature.files)) {
    const target = join(root, path);
    mkdirSync(dirname(target), { recursive: true });
    writeFileSync(target, content);
  }
  return root;
}
