import { createI18n, defineNamespace, localeFiles, pickLanguage } from '@moderato-dev/i18n';
import languages from '../../../../languages.json' with { type: 'json' };
import { featureMessages } from './features.js';
import './locales/messages.gen.js';

export const supportedLanguages: readonly string[] = [languages.base, ...languages.extra];

export const appMessages = defineNamespace(
  'app',
  localeFiles(import.meta.glob<Record<string, unknown>>('./locales/*.json', { import: 'default' })),
);

export const createAppI18n = (language: string = pickLanguage(supportedLanguages)) =>
  createI18n({
    language,
    baseLanguage: languages.base,
    namespaces: [appMessages, ...featureMessages],
  });
