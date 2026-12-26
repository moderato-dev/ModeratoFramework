import { createI18n, defineNamespace, pickLanguage } from '@moderato-dev/i18n';
import languages from '../../../../languages.json' with { type: 'json' };
import { featureMessages } from './features.js';
import './locales/messages.gen.js';

export const supportedLanguages: readonly string[] = [languages.base, ...languages.extra];

/** `./locales/nl.json` → `nl`: one loader per locale file, so a language needs no line here. */
const byLanguage = <T>(files: Record<string, T>) =>
  Object.fromEntries(
    Object.entries(files).map(([path, load]) => [
      path.slice(path.lastIndexOf('/') + 1, -'.json'.length),
      load,
    ]),
  );

export const appMessages = defineNamespace(
  'app',
  byLanguage(import.meta.glob<Record<string, unknown>>('./locales/*.json', { import: 'default' })),
);

export const createAppI18n = (language: string = pickLanguage(supportedLanguages)) =>
  createI18n({
    language,
    baseLanguage: languages.base,
    namespaces: [appMessages, ...featureMessages],
  });
