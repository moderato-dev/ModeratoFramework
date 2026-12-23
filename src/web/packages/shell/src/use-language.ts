import type { I18n } from '@moderato-dev/i18n';
import { useCallback, useSyncExternalStore } from 'react';

/** The app's current language; re-renders on `changeLanguage`. */
export function useLanguage(i18n: I18n | undefined): string | undefined {
  const subscribe = useCallback(
    (onChange: () => void) => {
      i18n?.on('languageChanged', onChange);
      return () => {
        i18n?.off('languageChanged', onChange);
      };
    },
    [i18n],
  );
  return useSyncExternalStore(subscribe, () => i18n?.language);
}
