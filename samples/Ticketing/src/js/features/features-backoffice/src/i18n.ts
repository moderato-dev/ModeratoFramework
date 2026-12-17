import { defineNamespace } from '@moderato-dev/i18n';
import './locales/messages.gen.js';

/** Register in the app: `createI18n({ namespaces: [backofficeMessages, …] })`. */
export const backofficeMessages = defineNamespace('backoffice', {
  en: () => import('./locales/en.json', { with: { type: 'json' } }),
  nl: () => import('./locales/nl.json', { with: { type: 'json' } }),
});
