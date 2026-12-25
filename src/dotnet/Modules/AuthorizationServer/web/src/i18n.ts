import { defineNamespace } from '@moderato-dev/i18n';
import './locales/messages.gen.js';

/** Register in the app: `createI18n({ namespaces: [applicationsMessages, …] })`. */
export const applicationsMessages = defineNamespace('authorization-server', {
  en: () => import('./locales/en.json', { with: { type: 'json' } }),
  nl: () => import('./locales/nl.json', { with: { type: 'json' } }),
  fr: () => import('./locales/fr.json', { with: { type: 'json' } }),
  de: () => import('./locales/de.json', { with: { type: 'json' } }),
});
