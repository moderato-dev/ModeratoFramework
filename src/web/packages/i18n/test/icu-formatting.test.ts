// @vitest-environment node
import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { formatIcu, type MessageValues } from '../src/icu/index.js';

interface SharedCases {
  timeZone: string;
  cases: {
    name: string;
    locale: string;
    pattern: string;
    values: Record<string, unknown>;
    expected: string;
  }[];
}

// The vectors shared with the backend (Moderato.Localization.Tests, FormattingTheSharedCases): a message formats
// identically in the browser and in a ProblemDetails `detail`.
const shared = JSON.parse(
  readFileSync(
    new URL(
      '../../../../../tests/Shared/LocalizationContract/icu-formatting.json',
      import.meta.url,
    ),
    'utf8',
  ),
) as SharedCases;

/** JSON number, string, boolean, null; `{ "date": ISO-8601 }` is a date. */
function toValues(values: Record<string, unknown>): MessageValues {
  return Object.fromEntries(
    Object.entries(values).map(([name, value]) => [
      name,
      typeof value === 'object' && value !== null
        ? new Date((value as { date: string }).date)
        : (value as never),
    ]),
  );
}

function format(locale: string, pattern: string, values: MessageValues = {}): string {
  return formatIcu(pattern, values, { locale, timeZone: 'UTC' });
}

describe('formatting an ICU message', () => {
  it.each(shared.cases)(
    'formats like the backend: $name',
    ({ locale, pattern, values, expected }) => {
      expect(formatIcu(pattern, toValues(values), { locale, timeZone: shared.timeZone })).toBe(
        expected,
      );
    },
  );

  it('formats full ICU in frontend-only messages, such as number skeletons', () => {
    expect(format('nl', '{amount, number, ::currency/EUR}', { amount: 1234.5 })).toBe(
      '€\u00a01.234,50',
    );
  });

  it('shows the time in the requested time zone', () => {
    const at = new Date(Date.UTC(2026, 11, 10, 14, 30, 15));
    expect(
      formatIcu('{d, time, short}', { d: at }, { locale: 'nl', timeZone: 'Europe/Brussels' }),
    ).toBe('15:30');
    expect(
      formatIcu('{d, date}', { d: at }, { locale: 'nl', timeZone: 'Pacific/Kiritimati' }),
    ).toBe('11-12-2026');
  });

  it('shows rich-text tags as literal text, like the backend', () => {
    expect(format('en', '<b>{name}</b>', { name: 'Ann' })).toBe('<b>Ann</b>');
  });

  it('shows a message with a missing argument unformatted instead of throwing', () => {
    expect(format('en', 'Hello {name}')).toBe('Hello {name}');
  });

  it('shows an invalid message unformatted instead of throwing', () => {
    expect(format('en', 'Broken {name')).toBe('Broken {name');
  });
});
