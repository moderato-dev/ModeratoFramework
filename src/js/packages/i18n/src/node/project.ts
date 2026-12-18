import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { generateMessageTypes, namespaceFromPackageName } from './generate.js';

export interface LocaleProjectOptions {
  /** Package root; default `process.cwd()`. */
  cwd?: string;
  /** Locale directory relative to `cwd`; default `src/locales`. */
  dir?: string;
  /** Base language; default the `base` of the nearest `languages.json` above `cwd` (the app's language list), else `en`. */
  baseLanguage?: string;
  /** Namespace; default derived from the package name (`features-accounts` → `accounts`). */
  namespace?: string;
  /** Generated file relative to `cwd`; default `<dir>/messages.gen.ts`. */
  out?: string;
}

export interface LocaleProject {
  dir: string;
  baseLanguage: string;
  baseFile: string;
  namespace: string;
  out: string;
}

export function resolveLocaleProject(options: LocaleProjectOptions = {}): LocaleProject {
  const cwd = resolve(options.cwd ?? process.cwd());
  const dir = join(cwd, options.dir ?? 'src/locales');
  const baseLanguage = options.baseLanguage ?? appBaseLanguage(cwd) ?? 'en';
  let namespace = options.namespace;
  if (!namespace) {
    const pkg = JSON.parse(readFileSync(join(cwd, 'package.json'), 'utf8')) as { name?: string };
    if (!pkg.name) throw new Error(`No --namespace and no name in ${join(cwd, 'package.json')}`);
    namespace = namespaceFromPackageName(pkg.name);
  }
  return {
    dir,
    baseLanguage,
    baseFile: join(dir, `${baseLanguage}.json`),
    namespace,
    out: options.out ? join(cwd, options.out) : join(dir, 'messages.gen.ts'),
  };
}

/** The `base` of the nearest `languages.json` at or above `dir` (`{ "base": "en", "extra": ["nl"] }`). */
export function appBaseLanguage(dir: string): string | undefined {
  for (let current = dir; ; current = dirname(current)) {
    const file = join(current, 'languages.json');
    if (existsSync(file)) return (JSON.parse(readFileSync(file, 'utf8')) as { base?: string }).base;
    if (dirname(current) === current) return undefined;
  }
}

/** The generated text for a project, normalized to LF. */
export function renderMessageTypes(project: LocaleProject): string {
  const messages = JSON.parse(readFileSync(project.baseFile, 'utf8')) as Record<string, unknown>;
  return generateMessageTypes({ namespace: project.namespace, source: `${project.baseLanguage}.json`, messages });
}

/** Writes the generated file when its content changed; returns whether it did. */
export function writeMessageTypes(project: LocaleProject): boolean {
  const text = renderMessageTypes(project);
  if (isUpToDate(project, text)) return false;
  writeFileSync(project.out, text);
  return true;
}

export function isUpToDate(project: LocaleProject, text = renderMessageTypes(project)): boolean {
  return existsSync(project.out) && readFileSync(project.out, 'utf8').replace(/\r\n/g, '\n') === text;
}
