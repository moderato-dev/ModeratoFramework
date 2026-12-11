import type { IcuArgument, IcuMessage, IcuPlural, IcuSelect, PluralCategory } from './ast.js';
import { parseIcu } from './parser.js';
import { selectPluralCategory } from './plural.js';

export type MessageValue = string | number | boolean | Date | null | undefined;
export type MessageValues = Readonly<Record<string, MessageValue>>;

export interface FormatOptions {
  /** BCP 47 locale of the request (`nl-BE`); numbers and dates use it, plural rules use its language. */
  locale: string;
  /** IANA time zone for dates and times; default: the browser's. */
  timeZone?: string;
}

interface Context {
  values: MessageValues;
  locale: string;
  timeZone: string | undefined;
}

/** What `#` shows: the plural number, or the placeholder when the argument is missing. */
type Pound = { number: number } | { name: string } | null;

const cache = new Map<string, ReturnType<typeof parseIcu>>();
const maxCached = 2000;

function parseCached(pattern: string): ReturnType<typeof parseIcu> {
  let parsed = cache.get(pattern);
  if (!parsed) {
    if (cache.size >= maxCached) cache.clear();
    parsed = parseIcu(pattern);
    cache.set(pattern, parsed);
  }
  return parsed;
}

/**
 * Formats a message exactly like Moderato.Localization's `IcuFormatter` (same subset, same output for en, nl, fr,
 * de). Never throws on data: a missing argument shows as `{name}` and picks `other`; `null` is empty text;
 * an invalid pattern is returned unformatted.
 */
export function formatIcu(pattern: string, values: MessageValues, options: FormatOptions): string {
  const parsed = parseCached(pattern);
  if (!parsed.message) return pattern;
  return formatMessage(parsed.message, values, options);
}

export function formatMessage(message: IcuMessage, values: MessageValues, options: FormatOptions): string {
  return append(message, { values, locale: options.locale, timeZone: options.timeZone }, null);
}

function append(message: IcuMessage, context: Context, pound: Pound): string {
  let out = '';
  for (const node of message.nodes) {
    switch (node.kind) {
      case 'text':
        out += node.text;
        break;
      case 'argument':
        out += formatArgument(node, context);
        break;
      case 'pound':
        out +=
          pound === null ? '#' : 'number' in pound ? formatNumber(pound.number, 'default', context) : `{${pound.name}}`;
        break;
      case 'plural':
        out += formatPlural(node, context);
        break;
      case 'select':
        out += append(choose(node, context), context, pound);
        break;
    }
  }
  return out;
}

function formatArgument(argument: IcuArgument, context: Context): string {
  if (!Object.hasOwn(context.values, argument.name)) return `{${argument.name}}`;
  const value = context.values[argument.name];
  if (value === null || value === undefined) return '';
  if (argument.type === 'simple' && value instanceof Date)
    return `${formatDate(value, 'date', 'default', context)} ${formatDate(value, 'time', 'short', context)}`;
  if ((argument.type === 'simple' || argument.type === 'number') && typeof value === 'number')
    return formatNumber(value, argument.style, context);
  if ((argument.type === 'date' || argument.type === 'time') && (value instanceof Date || typeof value === 'number'))
    return formatDate(value, argument.type, argument.style, context);
  if (typeof value === 'boolean') return value ? 'True' : 'False';
  if (value instanceof Date) return value.toISOString();
  return String(value);
}

function formatNumber(value: number, style: IcuArgument['style'], context: Context): string {
  if (style === 'percent') {
    // .NET "P0": the culture's percent pattern, with a plain space where CLDR has a (narrow) no-break space.
    return new Intl.NumberFormat(context.locale, { style: 'percent', maximumFractionDigits: 0 })
      .formatToParts(value)
      .map((p) => (p.type === 'literal' && /^\s+$/u.test(p.value) ? ' ' : p.value))
      .join('');
  }
  return new Intl.NumberFormat(context.locale, { maximumFractionDigits: style === 'integer' ? 0 : 3 }).format(value);
}

function formatDate(
  value: Date | number,
  type: 'date' | 'time',
  style: IcuArgument['style'],
  context: Context,
): string {
  const zone = context.timeZone ? { timeZone: context.timeZone } : {};
  // .NET: date → "d" (short date; default, short, medium) or "D" (long, full); time → "t" (short) or "T".
  const options: Intl.DateTimeFormatOptions =
    type === 'date'
      ? style === 'long' || style === 'full'
        ? { dateStyle: 'full', ...zone }
        : { year: 'numeric', month: 'numeric', day: 'numeric', ...zone }
      : style === 'short'
        ? { timeStyle: 'short', ...zone }
        : { timeStyle: 'medium', ...zone };
  return new Intl.DateTimeFormat(context.locale, options).format(value);
}

function formatPlural(plural: IcuPlural, context: Context): string {
  const value = context.values[plural.name];
  if (typeof value !== 'number' || !Number.isFinite(value)) return append(plural.other, context, { name: plural.name });
  for (const c of plural.cases) {
    if (c.exact === value) return append(c.message, context, { number: value - plural.offset });
  }
  const shown = value - plural.offset;
  const category: PluralCategory = selectPluralCategory(context.locale, Math.abs(shown), plural.isOrdinal);
  const match = plural.cases.find((c) => c.exact === null && c.category === category);
  return append(match ? match.message : plural.other, context, { number: shown });
}

function choose(select: IcuSelect, context: Context): IcuMessage {
  const value = context.values[select.name];
  if (value === null || value === undefined) return select.other;
  const key = typeof value === 'boolean' ? String(value) : value instanceof Date ? value.toISOString() : String(value);
  return select.cases.find((c) => c.key === key)?.message ?? select.other;
}
