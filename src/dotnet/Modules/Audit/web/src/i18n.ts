import { defineNamespace, type NamespaceDefinition } from '@moderato-dev/i18n';
import './locales/messages.gen.js';

/** Register in the app: `createI18n({ namespaces: [auditMessages, …] })`. */
export const auditMessages = defineNamespace('audit', {
  en: () => import('./locales/en.json', { with: { type: 'json' } }),
  nl: () => import('./locales/nl.json', { with: { type: 'json' } }),
  fr: () => import('./locales/fr.json', { with: { type: 'json' } }),
  de: () => import('./locales/de.json', { with: { type: 'json' } }),
});

type Texts = Record<string, unknown>;

/**
 * The texts of the app's own audit keys, from the locale files its modules have on the server:
 * `auditTexts(import.meta.glob('../../*\/*.Domain.Shared/locales/*.json', { import: 'default' }))`.
 */
export function auditTexts(files: Record<string, () => Promise<unknown>>): NamespaceDefinition {
  const byLanguage = new Map<string, (() => Promise<unknown>)[]>();
  for (const [path, load] of Object.entries(files)) {
    const language = path.slice(path.lastIndexOf('/') + 1, -'.json'.length);
    byLanguage.set(language, [...(byLanguage.get(language) ?? []), load]);
  }
  const loadAll = async (loaders: (() => Promise<unknown>)[]): Promise<Texts> => {
    const texts = (await Promise.all(loaders.map((load) => load()))) as Texts[];
    return Object.fromEntries(
      texts.flatMap(Object.entries<unknown>).filter(([key]) => key.startsWith('audit.')),
    );
  };
  return defineNamespace(
    'audit-texts',
    Object.fromEntries(
      [...byLanguage].map(([language, loaders]) => [language, () => loadAll(loaders)]),
    ),
  );
}
