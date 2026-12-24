import { I18nProvider, getTranslator, type I18n } from '@moderato-dev/i18n';
import { UiProvider } from '@moderato-dev/ui-contracts';
import type { ReactNode } from 'react';

export interface AccountProvidersProps {
  i18n: I18n;
  goTo: (url: string) => void;
  children: ReactNode;
}

/** Texts and navigation for the components; nothing of the shell. */
export function AccountProviders({ i18n, goTo, children }: AccountProvidersProps) {
  const pending = getTranslator(i18n, 'account')('pending');
  return (
    <I18nProvider i18n={i18n}>
      <UiProvider navigate={goTo} messages={{ button: { pending } }}>
        {children}
      </UiProvider>
    </I18nProvider>
  );
}
