import { defineNamespace } from '@moderato-dev/i18n';
import './locales/messages.gen.js';

export const accountMessages = defineNamespace('account', {
  en: () => import('./locales/en.json', { with: { type: 'json' } }),
  nl: () => import('./locales/nl.json', { with: { type: 'json' } }),
});
