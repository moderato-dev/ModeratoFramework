// @vitest-environment node
import { describe, expect, it } from 'vitest';
import { formatIcu, type MessageValues } from '../src/icu/index.js';

// Same vectors as the backend (tests/Moderato.Localization.Tests/FormattingAMessage.cs): a message formats
// identically in the browser and in a ProblemDetails `detail`.
const frenchGroup = ' ';
const at = new Date(Date.UTC(2026, 11, 10, 14, 30, 15));

function format(locale: string, pattern: string, values: MessageValues = {}): string {
  return formatIcu(pattern, values, { locale, timeZone: 'UTC' });
}

describe('formatting an ICU message', () => {
  it('replaces simple placeholders by their values', () => {
    expect(format('en', 'At most {maximum} accounts; you have {actual}.', { maximum: 5, actual: 6 })).toBe(
      'At most 5 accounts; you have 6.',
    );
  });

  it.each([
    ['en', '1,234,567'],
    ['nl', '1.234.567'],
    ['fr', `1${frenchGroup}234${frenchGroup}567`],
  ])('formats a number in a simple placeholder with the number format of the culture (%s)', (locale, expected) => {
    expect(format(locale, '{n}', { n: 1234567 })).toBe(expected);
  });

  it.each([
    ['en', '1,234.5'],
    ['nl', '1.234,5'],
    ['fr', `1${frenchGroup}234,5`],
  ])('shows grouping and up to three decimals for number (%s)', (locale, expected) => {
    expect(format(locale, '{n, number}', { n: 1234.5 })).toBe(expected);
    expect(format(locale, '{n, number}', { n: 1.23456 })).toMatch(/^1[.,]235$/);
  });

  it.each(['en', 'nl'])('rounds the integer number style (%s)', (locale) => {
    expect(format(locale, '{n, number, integer}', { n: 2.6 })).toBe('3');
  });

  it.each([
    ['en', '25%'],
    ['nl', '25%'],
    ['fr', '25 %'],
  ])('multiplies the percent style by a hundred (%s), with the plain space .NET writes', (locale, expected) => {
    expect(format(locale, '{p, number, percent}', { p: 0.25 })).toBe(expected);
  });

  it.each([
    ['en', '{d, date}', '12/10/2026'],
    ['nl', '{d, date}', '10-12-2026'],
    ['fr', '{d, date, short}', '10/12/2026'],
    ['en', '{d, date, medium}', '12/10/2026'],
    ['en', '{d, date, long}', 'Thursday, December 10, 2026'],
    ['nl', '{d, date, full}', 'donderdag 10 december 2026'],
    ['fr', '{d, date, long}', 'jeudi 10 décembre 2026'],
    ['nl', '{d, time, short}', '14:30'],
    ['fr', '{d, time}', '14:30:15'],
  ])('uses the date and time patterns of the culture (%s %s)', (locale, pattern, expected) => {
    expect(format(locale, pattern, { d: at })).toBe(expected);
  });

  it('formats a date in a simple placeholder as short date and short time', () => {
    expect(format('nl', '{d}', { d: at })).toBe('10-12-2026 14:30');
  });

  it.each([
    ['en', 0, 'no accounts'],
    ['en', 1, '1 account'],
    ['en', 2, '2 accounts'],
    ['en', 1.5, '1.5 accounts'],
    ['en', 1000, '1,000 accounts'],
    ['nl', 1, '1 account'],
    ['nl', 1.5, '1,5 accounts'],
    ['de', 1, '1 account'],
  ])('picks the exact plural match, then the category (%s %d)', (locale, n, expected) => {
    expect(format(locale, '{n, plural, =0 {no accounts} one {# account} other {# accounts}}', { n })).toBe(expected);
  });

  it.each([
    [0, '0 compte'],
    [1, '1 compte'],
    [1.5, '1,5 compte'],
    [2, '2 comptes'],
    [1000000, `1${frenchGroup}000${frenchGroup}000 de comptes`],
  ])('treats zero and fractions below two as one in French (%d)', (n, expected) => {
    expect(format('fr', '{n, plural, one {# compte} many {# de comptes} other {# comptes}}', { n })).toBe(expected);
  });

  it.each([
    [0, 'nobody'],
    [1, 'you'],
    [2, 'you and 1 other'],
    [3, 'you and 2 others'],
  ])('shifts the category and # by the plural offset, not exact matches (%d)', (n, expected) => {
    const pattern = '{n, plural, offset:1 =0 {nobody} =1 {you} one {you and # other} other {you and # others}}';
    expect(format('en', pattern, { n })).toBe(expected);
  });

  it.each([
    [1, '1st'],
    [2, '2nd'],
    [3, '3rd'],
    [4, '4th'],
    [11, '11th'],
    [12, '12th'],
    [13, '13th'],
    [21, '21st'],
    [22, '22nd'],
    [23, '23rd'],
    [111, '111th'],
  ])('uses the English ordinal categories (%d)', (p, expected) => {
    expect(format('en', '{p, selectordinal, one {#st} two {#nd} few {#rd} other {#th}}', { p })).toBe(expected);
  });

  it.each([
    ['nl', 1, '1e'],
    ['fr', 1, '1er'],
    ['fr', 2, '2e'],
  ])('uses the Dutch and French ordinal categories (%s %d)', (locale, p, expected) => {
    expect(format(locale, '{p, selectordinal, one {#er} other {#e}}', { p })).toBe(expected);
  });

  it.each([
    ['empty', 'The account name is required.'],
    ['too-long', 'The account name is too long.'],
    ['anything-else', 'The account name is not valid.'],
  ])('picks the matching select case or other (%s)', (reason, expected) => {
    const pattern =
      '{reason, select, empty {The account name is required.} too-long {The account name is too long.} other {The account name is not valid.}}';
    expect(format('en', pattern, { reason })).toBe(expected);
  });

  it.each([
    ['female', 1, 'She has 1 account.'],
    ['female', 3, 'She has 3 accounts.'],
    ['other', 3, 'They have 3 accounts.'],
  ])('nests select and plural (%s %d)', (gender, n, expected) => {
    const pattern =
      '{gender, select, female {She has {n, plural, one {# account} other {# accounts}}.} other {They have {n, plural, one {# account} other {# accounts}}.}}';
    expect(format('en', pattern, { gender, n })).toBe(expected);
  });

  it('uses the plural number for # in a select nested in a plural', () => {
    expect(format('en', '{n, plural, other {{kind, select, other {# accounts}}}}', { n: 3, kind: 'x' })).toBe(
      '3 accounts',
    );
  });

  it.each([
    ["It''s fine", "It's fine"],
    ["don't", "don't"],
    ["'{literal}' braces", '{literal} braces'],
    ["'{'quoted''s'}'", "{quoted's}"],
    ["{n, plural, other {'#' is #}}", '# is 3'],
    ['# outside a plural', '# outside a plural'],
  ])('escapes syntax characters with apostrophes: %s', (pattern, expected) => {
    expect(format('en', pattern, { n: 3 })).toBe(expected);
  });

  it('shows a missing argument as its placeholder and picks other', () => {
    expect(format('en', 'Hello {name}, you have {n, number} {n, plural, one {item} other {items}}')).toBe(
      'Hello {name}, you have {n} items',
    );
  });

  it('shows null as empty text', () => {
    expect(format('en', 'Hello {name}!', { name: null })).toBe('Hello !');
  });

  it('shows an invalid message unformatted instead of throwing', () => {
    expect(format('en', 'Broken {name')).toBe('Broken {name');
  });

  it('selects booleans as true/false', () => {
    expect(format('en', '{b, select, true {yes} other {no}}', { b: true })).toBe('yes');
  });
});
