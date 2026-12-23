import { existsSync, mkdirSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';

/** Relative path (forward slashes) → content of every generated file. */
export type GeneratedFiles = Record<string, string>;

export function readTree(
  root: string,
  directory = root,
  into: GeneratedFiles = {},
): GeneratedFiles {
  for (const entry of readdirSync(directory, { withFileTypes: true })) {
    const path = join(directory, entry.name);
    if (entry.isDirectory()) {
      readTree(root, path, into);
    } else {
      into[path.slice(root.length + 1).replace(/\\/g, '/')] = readFileSync(path, 'utf8').replace(
        /\r\n/g,
        '\n',
      );
    }
  }
  return into;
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
  if (
    existsSync(directory) &&
    readdirSync(directory).length > 0 &&
    !existsSync(join(directory, 'fetch.ts'))
  ) {
    throw new Error(
      `${directory} is not a generated folder (no fetch.ts): refusing to replace it. Choose another --output.`,
    );
  }
  rmSync(directory, { recursive: true, force: true });
  for (const [path, content] of Object.entries(files)) {
    const target = join(directory, path);
    mkdirSync(dirname(target), { recursive: true });
    writeFileSync(target, content);
  }
}
