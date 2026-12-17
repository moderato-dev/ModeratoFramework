import { createI18n, defineNamespace, pickLanguage } from '@moderato-dev/i18n';
import { featureMessages } from './features.js';
import './locales/messages.gen.js';

export const supportedLanguages = ['en', 'nl'] as const;

/** The app's own texts (layout, start page); every feature brings its own namespace. */
export const appMessages = defineNamespace('app', {
  en: () => import('./locales/en.json', { with: { type: 'json' } }),
  nl: () => import('./locales/nl.json', { with: { type: 'json' } }),
});

export const createAppI18n = (language: string = pickLanguage(supportedLanguages)) =>
  createI18n({ language, namespaces: [appMessages, ...featureMessages] });
