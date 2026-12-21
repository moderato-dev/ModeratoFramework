import { readdirSync, readFileSync, statSync } from 'node:fs';
import { extname, join } from 'node:path';
import { parameterTypes } from '../icu/parameters.js';
import { parseIcu } from '../icu/parser.js';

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

/** Placeholder names of each valid message; collects ICU errors. */
function placeholders(
  file: string,
  messages: Messages,
  errors: LocaleIssue[],
): Map<string, string[]> {
  const result = new Map<string, string[]>();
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
    result.set(key, [...parameterTypes(parsed.message).keys()].sort());
  }
  return result;
}

function sourceFiles(dir: string): string[] {
  return readdirSync(dir).flatMap((name) => {
    const path = join(dir, name);
    if (statSync(path).isDirectory()) {
      return name === 'node_modules' || name === 'dist' ? [] : sourceFiles(path);
    }
    return ['.ts', '.tsx', '.js', '.jsx'].includes(extname(name)) && !name.endsWith('.gen.ts')
      ? [path]
      : [];
  });
}

/** CI check (ADR-0009): every language has the base's keys and placeholders, valid ICU, no extras. */
export function validateLocales({ dir, baseLanguage, sources }: ValidateOptions): ValidationResult {
  const errors: LocaleIssue[] = [];
  const warnings: LocaleIssue[] = [];
  const baseFile = `${baseLanguage}.json`;
  const base = readMessages(join(dir, baseFile));
  if (base instanceof Error) {
    return { errors: [{ file: baseFile, message: `not valid JSON: ${base.message}` }], warnings };
  }
  const basePlaceholders = placeholders(baseFile, base, errors);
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
    const own = placeholders(file, messages, errors);
    for (const key of basePlaceholders.keys()) {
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
    for (const [key, names] of own) {
      const expected = basePlaceholders.get(key);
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
    const text = sourceFiles(sources)
      .map((f) => readFileSync(f, 'utf8'))
      .join('\n');
    // t(`state.${s}`): a t() call with a dotted template-literal prefix marks every key starting with it as used.
    const prefixes = [...text.matchAll(/\bt\(\s*`([\w.-]*\.)\$\{/g)].map((m) => m[1] ?? '');
    for (const key of basePlaceholders.keys()) {
      if (prefixes.some((prefix) => key.startsWith(prefix))) {
        continue;
      }
      const escaped = key.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
      if (!new RegExp(`['"\`]${escaped}['"\`]`).test(text)) {
        warnings.push({ file: baseFile, key, message: `unused key '${key}'` });
      }
    }
  }
  return { errors, warnings };
}
