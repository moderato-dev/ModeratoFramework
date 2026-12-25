import { readdirSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { parameterTypes } from '../icu/parameters.js';
import { parseIcu, type MessageFormatElement } from '../icu/parser.js';
import { parameterFormats } from '../icu/shared-forms.js';
import { forbiddenForms, readSharedMessages } from './shared-messages.js';
import { unusedKeys } from './unused-keys.js';

export interface LocaleIssue {
  file: string;
  key?: string;
  message: string;
}

export interface ValidateOptions {
  /** Directory with `<language>.json` files. */
  dir: string;
  baseLanguage: string;
  /** Source directory scanned for key usage (unused keys become warnings; a `t()` call with a dotted template-literal prefix such as ``t(`state.${s}`)`` marks its keys used). */
  sources?: string;
  /** The backend's `locales` directories: a message with a key of theirs may only use forms both sides format alike (ADR-0045). */
  shared?: readonly string[];
}

export interface ValidationResult {
  errors: LocaleIssue[];
  warnings: LocaleIssue[];
}

type Messages = Record<string, unknown>;

function readMessages(path: string): Messages | Error {
  try {
    const data: unknown = JSON.parse(readFileSync(path, 'utf8'));
    if (typeof data !== 'object' || data === null || Array.isArray(data)) {
      return new Error('not a JSON object');
    }
    return data as Messages;
  } catch (e) {
    return e instanceof Error ? e : new Error(String(e));
  }
}

function parsedMessages(
  file: string,
  messages: Messages,
  errors: LocaleIssue[],
): Map<string, MessageFormatElement[]> {
  const result = new Map<string, MessageFormatElement[]>();
  for (const [key, value] of Object.entries(messages)) {
    if (key.startsWith('@')) {
      continue;
    }
    if (typeof value !== 'string') {
      errors.push({ file, key, message: `'${key}' is not a string` });
      continue;
    }
    const parsed = parseIcu(value);
    if (!parsed.message) {
      errors.push({
        file,
        key,
        message: `'${key}' is not valid ICU at ${parsed.error.position}: ${parsed.error.reason}`,
      });
      continue;
    }
    result.set(key, parsed.message);
  }
  return result;
}

const placeholders = (message: MessageFormatElement[]): string[] =>
  [...parameterTypes(message).keys()].sort();

/** CI check (ADR-0009): every language has the base's keys and placeholders, valid ICU, no extras. */
export function validateLocales({
  dir,
  baseLanguage,
  sources,
  shared = [],
}: ValidateOptions): ValidationResult {
  const errors: LocaleIssue[] = [];
  const warnings: LocaleIssue[] = [];
  const baseFile = `${baseLanguage}.json`;
  const base = readMessages(join(dir, baseFile));
  if (base instanceof Error) {
    return { errors: [{ file: baseFile, message: `not valid JSON: ${base.message}` }], warnings };
  }
  const baseMessages = parsedMessages(baseFile, base, errors);
  const sharedMessages = readSharedMessages(shared, baseLanguage);
  const checkShared = (file: string, messages: Map<string, MessageFormatElement[]>): void => {
    for (const [key, message] of messages) {
      const formats = sharedMessages.get(key);
      if (formats) {
        const known = [formats, parameterFormats(baseMessages.get(key) ?? [])];
        errors.push(
          ...forbiddenForms(key, message, known).map((text) => ({ file, key, message: text })),
        );
      }
    }
  };
  checkShared(baseFile, baseMessages);
  for (const key of Object.keys(base).filter((k) => k.startsWith('@'))) {
    if (!Object.hasOwn(base, key.slice(1))) {
      errors.push({ file: baseFile, key, message: `metadata '${key}' has no message` });
    }
  }

  const files = readdirSync(dir)
    .filter((f) => f.endsWith('.json') && f !== baseFile)
    .sort();
  for (const file of files) {
    const messages = readMessages(join(dir, file));
    if (messages instanceof Error) {
      errors.push({ file, message: `not valid JSON: ${messages.message}` });
      continue;
    }
    const own = parsedMessages(file, messages, errors);
    checkShared(file, own);
    for (const key of baseMessages.keys()) {
      if (!Object.hasOwn(messages, key)) {
        errors.push({ file, key, message: `missing key '${key}'` });
      }
    }
    for (const key of Object.keys(messages)) {
      if (key.startsWith('@')) {
        errors.push({ file, key, message: `metadata '${key}' belongs in ${baseFile} only` });
      } else if (!Object.hasOwn(base, key)) {
        errors.push({ file, key, message: `extra key '${key}' (not in ${baseFile})` });
      }
    }
    for (const [key, message] of own) {
      const names = placeholders(message);
      const baseMessage = baseMessages.get(key);
      const expected = baseMessage && placeholders(baseMessage);
      if (expected && expected.join() !== names.join()) {
        const show = (list: string[]): string =>
          list.length ? list.map((n) => `{${n}}`).join(', ') : 'none';
        errors.push({
          file,
          key,
          message: `'${key}' has placeholders ${show(names)}; ${baseFile} has ${show(expected)}`,
        });
      }
    }
  }

  if (sources) {
    for (const key of unusedKeys([...baseMessages.keys()], sources)) {
      warnings.push({ file: baseFile, key, message: `unused key '${key}'` });
    }
  }
  return { errors, warnings };
}
