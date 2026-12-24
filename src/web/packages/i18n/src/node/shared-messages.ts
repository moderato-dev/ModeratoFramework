import { existsSync, readdirSync, readFileSync } from 'node:fs';
import { basename, join } from 'node:path';
import { parseIcu, type MessageFormatElement } from '../icu/parser.js';
import {
  bareParameters,
  hasPoundInSelect,
  parameterFormats,
  type ParameterFormat,
} from '../icu/shared-forms.js';

/** Key of a backend message → the placeholders it formats as a number, date or time. */
export type SharedMessages = ReadonlyMap<string, ReadonlyMap<string, ParameterFormat>>;

const skipped = new Set(['node_modules', 'bin', 'obj', 'dist', 'artifacts']);

const directories = (dir: string): string[] =>
  existsSync(dir)
    ? readdirSync(dir, { withFileTypes: true })
        .filter((entry) => entry.isDirectory() && !skipped.has(entry.name))
        .map((entry) => join(dir, entry.name))
        .sort()
    : [];

const localeDirs = (dir: string): string[] =>
  directories(dir).flatMap((child) =>
    basename(child) === 'locales' ? [child] : localeDirs(child),
  );

/** The `locales` folders of the app's modules: `src/<Module>/<Module>.Domain.Shared`. */
export const backendLocaleDirs = (appRoot: string): string[] =>
  directories(join(appRoot, 'src'))
    .flatMap(directories)
    .filter((project) => project.endsWith('.Domain.Shared'))
    .flatMap(localeDirs);

/** The backend's messages in its base language; a file or message that is not valid is the backend build's to report. */
export function readSharedMessages(dirs: readonly string[], baseLanguage: string): SharedMessages {
  const messages = new Map<string, ReadonlyMap<string, ParameterFormat>>();
  for (const file of dirs.map((dir) => join(dir, `${baseLanguage}.json`)).filter(existsSync)) {
    for (const [key, pattern] of entriesOf(file)) {
      const { message } = parseIcu(pattern);
      if (message) {
        messages.set(key, parameterFormats(message));
      }
    }
  }
  return messages;
}

function entriesOf(file: string): [string, string][] {
  try {
    return Object.entries(JSON.parse(readFileSync(file, 'utf8')) as Record<string, unknown>).filter(
      (entry): entry is [string, string] =>
        !entry[0].startsWith('@') && typeof entry[1] === 'string',
    );
  } catch {
    return [];
  }
}

/** The forms of a message shared with the backend that the two sides format differently (ADR-0045). */
export function forbiddenForms(
  key: string,
  message: MessageFormatElement[],
  known: readonly ReadonlyMap<string, ParameterFormat>[],
): string[] {
  const formats = [...known, parameterFormats(message)];
  const problems = [...bareParameters(message)].flatMap((name) => {
    const format = formats.find((candidate) => candidate.has(name))?.get(name);
    return format
      ? [
          `'${key}' is shared with the backend, which formats {${name}} differently: write {${name}, ${format}}`,
        ]
      : [];
  });
  if (hasPoundInSelect(message)) {
    problems.push(
      `'${key}' is shared with the backend, which shows the number for '#' in a select inside a plural: put the plural inside the select, or write {name, number}`,
    );
  }
  return problems;
}
