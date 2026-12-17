import type { i18n as I18n } from 'i18next';
import { use, useMemo, useSyncExternalStore, type ReactNode } from 'react';
import { I18nContext, I18nextProvider, useTranslation as useI18nextTranslation } from 'react-i18next';
import {
  formatMessageKey,
  getTranslator,
  type Namespace,
  type ResourceNamespaceMap,
  type TypedTranslate,
} from './runtime.js';

export function I18nProvider({ i18n, children }: { i18n: I18n; children: ReactNode }) {
  return <I18nextProvider i18n={i18n}>{children}</I18nextProvider>;
}

export interface Translation<N extends Namespace> {
  t: TypedTranslate<ResourceNamespaceMap[N]>;
  /** Current language (`nl-BE`): also pass it to `Intl` APIs. */
  language: string;
  i18n: I18n;
}

/** Typed keys and ICU parameters of one namespace; re-renders on language change. */
export function useTranslation<N extends Namespace>(namespace: N): Translation<N> {
  const { i18n } = useI18nextTranslation(namespace);
  const language = i18n.language;
  // eslint-disable-next-line react-hooks/exhaustive-deps -- a new translator per language
  const t = useMemo(() => getTranslator(i18n, namespace), [i18n, namespace, language]);
  return { t, language, i18n };
}

/** Formats a backend `messageKey` + `parameters` from the catalogue (`formatMessageKey`); `undefined` without an `I18nProvider`. Re-renders on language change. */
export function useMessageKeyFormatter(): (key: string, parameters?: Record<string, unknown>) => string | undefined {
  const i18n = use(I18nContext)?.i18n;
  const language = useSyncExternalStore(
    (notify) => {
      i18n?.on('languageChanged', notify);
      return () => i18n?.off('languageChanged', notify);
    },
    () => i18n?.language,
  );
  // eslint-disable-next-line react-hooks/exhaustive-deps -- a new formatter per language
  return useMemo(
    () => (key, parameters) => (i18n ? formatMessageKey(i18n, key, parameters) : undefined),
    [i18n, language],
  );
}
