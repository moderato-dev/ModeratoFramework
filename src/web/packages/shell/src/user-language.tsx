import type { I18n } from '@moderato-dev/i18n';
import { useEffect } from 'react';
import { useAuth } from './use-auth.js';

/** Shows the app in the language the user chose in the account (`/bff/user`), also after a save; none chosen: the browser's stays. */
export function UserLanguage({ i18n }: { i18n: I18n | undefined }) {
  const language = useAuth().user.language;
  useEffect(() => {
    if (i18n && language && i18n.language !== language) {
      void i18n.changeLanguage(language);
    }
  }, [i18n, language]);
  return null;
}
