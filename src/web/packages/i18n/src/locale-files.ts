/** `./locales/nl.json` → `nl`. Throws for a file name that is no language tag. */
export function languageOfFile(path: string): string {
  const name = path.slice(path.lastIndexOf('/') + 1);
  const language = /^([a-z]{2,3}(?:-[A-Za-z0-9]+)*)\.json$/.exec(name)?.[1];
  if (!language) {
    throw new Error(
      `'${path}' is no locale file: expected a language tag like 'nl.json' or 'nl-BE.json'.`,
    );
  }
  return language;
}

/**
 * One loader per language from a glob of locale files:
 * `defineNamespace('app', localeFiles(import.meta.glob('./locales/*.json', { import: 'default' })))`.
 * The glob stays literal in the app, because Vite reads it at build time.
 */
export function localeFiles<T>(files: Readonly<Record<string, T>>): Record<string, T> {
  return Object.fromEntries(
    Object.entries(files).map(([path, load]) => [languageOfFile(path), load]),
  );
}
