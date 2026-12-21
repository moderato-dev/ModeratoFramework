// @vitest-environment node
import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { parameterTypes, parseIcu } from '../src/icu/index.js';

// Invalid patterns shared with the backend (Moderato.Localization.Tests, FormattingTheSharedCases).
const shared = JSON.parse(
  readFileSync(
    new URL(
      '../../../../../tests/Shared/LocalizationContract/icu-formatting.json',
      import.meta.url,
    ),
    'utf8',
  ),
) as { invalid: string[] };

describe('parsing an ICU message', () => {
  it.each([
    ['Plain text', []],
    ['At most {maximum} accounts; you have {actual}.', ['maximum', 'actual']],
    ['{n, number} and {n, number, integer} and {p, number, percent}', ['n', 'p']],
    ['{d, date} {d, date, short} {t, time, full}', ['d', 't']],
    ['{count, plural, =0 {none} one {# item} other {# items of {owner}}}', ['count', 'owner']],
    ['{place, selectordinal, one {#st} two {#nd} few {#rd} other {#th}}', ['place']],
    [
      '{reason, select, empty {Required.} tooLong {Too long.} other {Invalid {name}.}}',
      ['reason', 'name'],
    ],
    ['{count, plural, offset:1 one {you} other {you and # others}}', ['count']],
    ["It''s '{literal}' text", []],
  ])(
    'a valid message lists its placeholders in order of appearance: %s',
    (pattern, placeholders) => {
      const result = parseIcu(pattern);
      expect(result.error).toBeUndefined();
      expect([...parameterTypes(result.message ?? []).keys()]).toEqual(placeholders);
    },
  );

  it('records how each placeholder is used and the select keys', () => {
    const result = parseIcu(
      '{s, select, a {{n, number}} b {{d, date}} other {{n, plural, other {#}}}}',
    );
    const types = parameterTypes(result.message ?? []);
    expect(types.get('s')).toEqual({
      name: 's',
      kinds: new Set(['select']),
      selectKeys: ['a', 'b'],
    });
    expect(types.get('n')?.kinds).toEqual(new Set(['number', 'plural']));
    expect(types.get('d')?.kinds).toEqual(new Set(['date']));
  });

  it.each(shared.invalid)('rejects what the backend rejects: %s', (pattern) => {
    expect(parseIcu(pattern).error).toBeDefined();
  });

  it.each([
    ['Unclosed {name', 9, 'EXPECT_ARGUMENT_CLOSING_BRACE'],
    ['{n, plural, one {x} one {y} other {z}}', 20, 'DUPLICATE_PLURAL_ARGUMENT_SELECTOR'],
  ])('an invalid message reports the reason and position: %s', (pattern, position, reason) => {
    expect(parseIcu(pattern).error).toEqual({ position, reason });
  });

  it('accepts full ICU (number and date skeletons) in frontend-only messages', () => {
    expect(parseIcu('{n, number, ::currency/EUR} {d, date, ::yyyyMMMd}').error).toBeUndefined();
  });

  it('treats angle brackets as literal text (no rich-text tags), like the backend', () => {
    const result = parseIcu('<b>{name}</b>');
    expect(result.error).toBeUndefined();
    expect([...parameterTypes(result.message ?? []).keys()]).toEqual(['name']);
  });
});
