import { readdirSync, readFileSync, statSync } from 'node:fs';
import { basename, join } from 'node:path';
import type { ModuleDocuments } from './generate.js';

// The host build names a module document after the module; the combined document is <App>.Host.json.
const moduleFile = /^([a-z0-9-]+)\.json$/;

/** The module documents at `input`: the host's `openapi` folder, or one `<module>.json`. */
export function moduleDocuments(input: string): ModuleDocuments {
  const isFolder = statSync(input).isDirectory();
  const paths = isFolder
    ? readdirSync(input)
        .filter((file) => file.endsWith('.json'))
        .sort()
        .map((file) => join(input, file))
    : [input];
  if (paths.length === 0) {
    throw new Error(`moderato-api: no OpenAPI document in ${input}. Run dotnet build first.`);
  }
  const documents: ModuleDocuments = {};
  for (const path of paths) {
    const module = moduleFile.exec(basename(path))?.[1];
    if (module !== undefined) {
      documents[module] = JSON.parse(readFileSync(path, 'utf8')) as Record<string, unknown>;
    } else if (!isFolder) {
      throw new Error(
        `moderato-api: ${basename(path)} is not a module document (<module>.json). Pass the openapi folder as --input.`,
      );
    }
  }
  return documents;
}
