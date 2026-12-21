import i18next, { type BackendModule, type I18nFormatModule, type i18n as I18n } from 'i18next';
import { formatIcu, formatIcuStrict, type MessageValues } from './icu/formatter.js';

/** Namespace → its messages type. Each package augments it from its generated `messages.gen.ts`. */
// eslint-disable-next-line @typescript-eslint/no-empty-object-type -- augmented per package
export interface ResourceNamespaceMap {}

export type NoParameters = Record<string, never>;
export type Namespace = Extract<keyof ResourceNamespaceMap, string>;

type ArgsFor<P> = [P] extends [NoParameters] ? [values?: NoParameters] : [values: P];

/** `t` with typed keys and ICU parameters of one namespace. */
export type TypedTranslate<M> = <K extends keyof M & string>(
  key: K,
  ...values: ArgsFor<M[K]>
) => string;

type Messages = Record<string, unknown>;
type Loader = () => Messages | { default: Messages } | Promise<Messages | { default: Messages }>;

export interface NamespaceDefinition<N extends string = string> {
  name: N;
  /** Language → loader; baked into the build (dynamic import per language). */
  languages: Readonly<Record<string, Loader>>;
}

/** A package's translations: `defineNamespace('accounts', { en: () => import('./locales/en.json'), … })`. */
export function defineNamespace<N extends string>(
  name: N,
  languages: Readonly<Record<string, Loader>>,
): NamespaceDefinition<N> {
  return { name, languages };
}

export interface CreateI18nOptions {
  /** Requested language (`nl-BE`): formats numbers and dates; texts come from `nl-BE`, `nl`, then the base. */
  language: string;
  /** Base language and last fallback. Default `en`. */
  baseLanguage?: string;
  namespaces: readonly NamespaceDefinition[];
  /** Time zone for dates in messages; default the browser's. */
  timeZone?: string;
  /** Optional external overlay at runtime: namespace → key → message. */
  overlay?: (language: string) => Promise<Record<string, Record<string, string>> | undefined>;
}

/** A JSON module (`import('./en.json')`) or the messages themselves; drops `@key` metadata. */
function messagesOf(loaded: Messages | { default: Messages }): Record<string, string> {
  const inner: unknown = 'default' in loaded ? loaded.default : undefined;
  const messages = typeof inner === 'object' && inner !== null ? (inner as Messages) : loaded;
  return Object.fromEntries(
    Object.entries(messages).filter(
      (entry): entry is [string, string] =>
        !entry[0].startsWith('@') && typeof entry[1] === 'string',
    ),
  );
}

function bundledBackend(namespaces: readonly NamespaceDefinition[]): BackendModule {
  const byName = new Map(namespaces.map((n) => [n.name, n]));
  return {
    type: 'backend',
    callbackApi: true,
    init: () => undefined,
    read(language, namespace, callback) {
      const loader = byName.get(namespace)?.languages[language];
      if (!loader) {
        callback(null, {});
        return;
      }
      Promise.resolve(loader())
        .then((loaded) => {
          callback(null, messagesOf(loaded));
        })
        .catch((e: unknown) => {
          callback(e instanceof Error ? e : String(e), false);
        });
    },
  };
}

/** An invalid locale would make every message fall back to its unformatted text, silently. */
function assertLocale(locale: string): void {
  try {
    Intl.getCanonicalLocales(locale);
  } catch {
    throw new RangeError(
      `@moderato-dev/i18n: '${locale}' is not a BCP 47 locale (write 'en-US', not 'en_US').`,
    );
  }
}

/** i18next message format = ICU via FormatJS `intl-messageformat`; disables i18next's own plural/context suffixes. */
export function icuFormat(options: { timeZone?: string | undefined } = {}): I18nFormatModule {
  const validLocales = new Set<string>();
  return {
    type: 'i18nFormat',
    parse(res: unknown, opts: { values?: MessageValues } | undefined, lng: string | undefined) {
      if (typeof res !== 'string') {
        return res;
      }
      const locale = lng ?? 'en';
      if (!validLocales.has(locale)) {
        assertLocale(locale);
        validLocales.add(locale);
      }
      return formatIcu(res, opts?.values ?? {}, {
        locale,
        ...(options.timeZone ? { timeZone: options.timeZone } : {}),
      });
    },
    addLookupKeys: () => undefined,
  };
}

/** A ready i18next instance for the app (the shell calls this once). */
export async function createI18n(options: CreateI18nOptions): Promise<I18n> {
  const baseLanguage = options.baseLanguage ?? 'en';
  const instance = i18next.createInstance();
  instance.use(bundledBackend(options.namespaces)).use(icuFormat({ timeZone: options.timeZone }));
  await instance.init({
    lng: options.language,
    fallbackLng: baseLanguage,
    ns: options.namespaces.map((n) => n.name),
    defaultNS: false,
    keySeparator: false,
    nsSeparator: false,
    returnNull: false,
    interpolation: { escapeValue: false },
    react: { useSuspense: false },
  });
  if (options.overlay) {
    for (const language of instance.languages) {
      const overlay = await options.overlay(language);
      for (const [ns, entries] of Object.entries(overlay ?? {})) {
        instance.addResources(language, ns, entries);
      }
    }
  }
  return instance;
}

/** Typed translator outside React (loaders, error mapping). */
export function getTranslator<N extends Namespace>(
  i18n: I18n,
  namespace: N,
): TypedTranslate<ResourceNamespaceMap[N]> {
  const t = i18n.getFixedT(null, namespace);
  return ((key: string, values?: MessageValues) =>
    t(key, { values } as never) as unknown as string) as TypedTranslate<ResourceNamespaceMap[N]>;
}

/**
 * The text of a backend `messageKey` (ADR-0009) from the first of `options.ns` that has it, ICU-formatted with the
 * ProblemDetails `parameters` (ISO date strings work for `date`/`time` arguments). `undefined` when no namespace has
 * the key, an argument is missing or the message does not format: the caller falls back to the backend's `detail`.
 */
export function formatMessageKey(
  i18n: I18n,
  key: string,
  parameters: Record<string, unknown> = {},
): string | undefined {
  const namespaces = (i18n.options.ns as string[] | undefined) ?? [];
  const namespace = namespaces.find((ns) => i18n.exists(key, { ns }));
  if (namespace === undefined) {
    return undefined;
  }
  const pattern = [i18n.language, ...i18n.languages]
    .map((language) => i18n.getResource(language, namespace, key) as unknown)
    .find((resource): resource is string => typeof resource === 'string');
  if (pattern === undefined) {
    return undefined;
  }
  try {
    return formatIcuStrict(pattern, parameters, { locale: i18n.language });
  } catch {
    return undefined;
  }
}

/** First preferred language whose language part is supported; otherwise the first supported one. */
export function pickLanguage(
  supported: readonly string[],
  preferred: readonly string[] = typeof navigator === 'undefined' ? [] : navigator.languages,
): string {
  const languageOf = (tag: string): string => (tag.split('-')[0] ?? tag).toLowerCase();
  const found = preferred.find((p) => supported.some((s) => languageOf(s) === languageOf(p)));
  return found ?? supported[0] ?? 'en';
}
