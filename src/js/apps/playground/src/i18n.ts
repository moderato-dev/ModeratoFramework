import { createI18n, pickLanguage } from '@moderato-dev/i18n';
import { demoMessages } from '@playground/features-demo';

export const supportedLanguages = ['en', 'nl', 'fr', 'de'] as const;

export const createAppI18n = (language: string = pickLanguage(supportedLanguages)) =>
  createI18n({ language, namespaces: [demoMessages] });
