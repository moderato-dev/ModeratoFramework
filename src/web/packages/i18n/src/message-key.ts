import { type i18n as I18n } from 'i18next';
import { formatIcuStrict } from './icu/formatter.js';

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
