import type { I18n } from '@moderato-dev/i18n';
import { shellLocales, type ShellKey } from './locales/index.js';
import { englishText, toShellMessages, type ShellMessages } from './messages.js';

/** The i18n namespace of the shell's texts. */
export const shellNamespace = 'shell';

/** Adds the shell's texts (every language it has) to the app's i18n; the app lists no shell keys. */
export function addShellNamespace(i18n: I18n): void {
  for (const [language, messages] of Object.entries(shellLocales)) {
    if (!i18n.hasResourceBundle(language, shellNamespace))
      i18n.addResourceBundle(language, shellNamespace, messages, true, false);
  }
}

/** The shell's texts in the app's current language; English where the shell has no text in it (nor in the app's base language). */
export function shellMessagesOf(i18n: I18n): ShellMessages {
  addShellNamespace(i18n);
  const t = i18n.getFixedT(null, shellNamespace);
  return toShellMessages((key: ShellKey, values) =>
    i18n.exists(key, { ns: shellNamespace })
      ? (t(key, { values } as never) as unknown as string)
      : englishText(key, values),
  );
}

/** Keeps `<html lang>` on the app's language (WCAG 3.1.1), also after `changeLanguage`. Returns the unsubscribe. */
export function followDocumentLanguage(i18n: I18n, root: HTMLElement = document.documentElement): () => void {
  const apply = (language: string) => {
    root.lang = language;
  };
  apply(i18n.language);
  i18n.on('languageChanged', apply);
  return () => {
    i18n.off('languageChanged', apply);
  };
}
