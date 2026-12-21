import { TYPE, type MessageFormatElement } from '@formatjs/icu-messageformat-parser';
import { IntlMessageFormat, type Formats } from 'intl-messageformat';

export type MessageValue = string | number | boolean | Date | null | undefined;
export type MessageValues = Readonly<Record<string, MessageValue>>;

export interface FormatOptions {
  /** BCP 47 locale of the request (`nl-BE`): numbers, dates and plural rules. */
  locale: string;
  /** IANA time zone for dates and times; default: the browser's. */
  timeZone?: string;
}

const numeric = { year: 'numeric', month: 'numeric', day: 'numeric' } as const;
const written = { weekday: 'long', year: 'numeric', month: 'long', day: 'numeric' } as const;
const withSeconds = {
  hour: 'numeric',
  minute: 'numeric',
  second: 'numeric',
  timeZoneName: undefined,
} as const;

/**
 * The date and time styles of Moderato.Localization (.NET `d`, `D`, `t`, `T`), so a message formats identically in
 * the browser and in a ProblemDetails `detail` (tests/Shared/LocalizationContract).
 */
const formats: Partial<Formats> = {
  date: { short: numeric, medium: numeric, long: written, full: written },
  time: { medium: withSeconds, long: withSeconds, full: withSeconds },
};

const maxCached = 2000;
const cache = new Map<string, IntlMessageFormat>();
const intlCache = new Map<string, unknown>();

/** One Intl formatter per locale and options (they are expensive to create). */
function memoized<T>(kind: string, create: () => T, ...key: unknown[]): T {
  const id = `${kind}\u0000${JSON.stringify(key)}`;
  let formatter = intlCache.get(id) as T | undefined;
  if (!formatter) {
    if (intlCache.size >= maxCached) {
      intlCache.clear();
    }
    formatter = create();
    intlCache.set(id, formatter);
  }
  return formatter;
}

function compile(pattern: string, { locale, timeZone }: FormatOptions): IntlMessageFormat {
  const key = `${locale}\u0000${timeZone ?? ''}\u0000${pattern}`;
  let compiled = cache.get(key);
  if (!compiled) {
    if (cache.size >= maxCached) {
      cache.clear();
    }
    compiled = new IntlMessageFormat(pattern, locale, formats, {
      ignoreTag: true,
      formatters: {
        getNumberFormat: (locales, options) =>
          // FormatJS's option type is a superset of the DOM lib's (ES2025 `trailingZeroDisplay` values).
          memoized(
            'number',
            () => new Intl.NumberFormat(locales, options as Intl.NumberFormatOptions),
            locales,
            options,
          ),
        getDateTimeFormat: (locales, options) =>
          memoized(
            'date',
            () => new Intl.DateTimeFormat(locales, { timeZone, ...options }),
            locales,
            timeZone,
            options,
          ),
        getPluralRules: (locales, options) =>
          memoized('plural', () => new Intl.PluralRules(locales, options), locales, options),
      },
    });
    cache.set(key, compiled);
  }
  return compiled;
}

/** FormatJS prints a falsy value that is no number or string as '' (`false`); the backend prints `true`/`false`. */
function withBooleansAsText(values: MessageValues): MessageValues {
  if (!Object.values(values).some((value) => typeof value === 'boolean')) {
    return values;
  }
  return Object.fromEntries(
    Object.entries(values).map(([name, value]) => [
      name,
      typeof value === 'boolean' ? String(value) : value,
    ]),
  );
}

const isoDate = /^\d{4}-\d{2}-\d{2}(T\d{2}:\d{2}(:\d{2}(\.\d+)?)?(Z|[+-]\d{2}:\d{2})?)?$/;
const dateOnly = /^(\d{4})-(\d{2})-(\d{2})$/;

/** A date-only string is a calendar day: `new Date(value)` would be UTC midnight, the day before west of UTC. */
function toDate(value: string): Date {
  const match = dateOnly.exec(value);
  return match
    ? new Date(Number(match[1]), Number(match[2]) - 1, Number(match[3]))
    : new Date(value);
}

/** The names of the `{x, date}` and `{x, time}` arguments, also inside plural and select options. */
function dateArguments(
  elements: readonly MessageFormatElement[],
  names = new Set<string>(),
): Set<string> {
  for (const element of elements) {
    if (element.type === TYPE.date || element.type === TYPE.time) {
      names.add(element.value);
    } else if (element.type === TYPE.plural || element.type === TYPE.select) {
      for (const option of Object.values(element.options)) {
        dateArguments(option.value, names);
      }
    }
  }
  return names;
}

/**
 * Like `formatIcu`, but throws on an invalid message or a missing argument. ProblemDetails `parameters` are JSON, so an
 * ISO date string for a `{x, date}` or `{x, time}` argument becomes a `Date` first.
 */
export function formatIcuStrict(
  pattern: string,
  values: Readonly<Record<string, unknown>>,
  options: FormatOptions,
): string {
  const compiled = compile(pattern, options);
  const dated = dateArguments(compiled.getAst());
  const converted = Object.fromEntries(
    Object.entries(values).map(([name, value]) => [
      name,
      dated.has(name) && typeof value === 'string' && isoDate.test(value) ? toDate(value) : value,
    ]),
  );
  const result = compiled.format(withBooleansAsText(converted as MessageValues));
  return Array.isArray(result) ? result.join('') : String(result);
}

/**
 * Formats an ICU message with FormatJS `intl-messageformat`. Never throws: an invalid message, or one with a missing
 * argument, is returned unformatted (the generated parameter types prevent the latter).
 */
export function formatIcu(pattern: string, values: MessageValues, options: FormatOptions): string {
  try {
    return formatIcuStrict(pattern, values, options);
  } catch {
    return pattern;
  }
}
