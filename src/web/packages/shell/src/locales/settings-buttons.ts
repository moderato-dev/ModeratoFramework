import type { ShellKey } from './en.js';

type SomeTexts = Partial<Record<ShellKey, string>>;

// French and German have only the buttons of `SettingsForm`, for the modules in those languages; the rest is English.
export const fr: SomeTexts = {
  'settings.save': 'Enregistrer',
  'settings.useDefault': 'Utiliser la valeur par défaut',
};

export const de: SomeTexts = {
  'settings.save': 'Speichern',
  'settings.useDefault': 'Standard verwenden',
};
