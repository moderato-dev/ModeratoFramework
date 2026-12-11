// @vitest-environment node
import { describe, expect, it } from 'vitest';
import { parseIcu } from '../src/icu/index.js';

// Same vectors as the backend (tests/Moderato.Localization.Tests/ParsingAMessage.cs): both sides accept the same subset.
describe('parsing an ICU message', () => {
  it.each([
    ['Plain text', []],
    ['At most {maximum} accounts; you have {actual}.', ['maximum', 'actual']],
    ['{n, number} and {n, number, integer} and {p, number, percent}', ['n', 'p']],
    ['{d, date} {d, date, short} {t, time, full}', ['d', 't']],
    ['{count, plural, =0 {none} one {# item} other {# items of {owner}}}', ['count', 'owner']],
    ['{place, selectordinal, one {#st} two {#nd} few {#rd} other {#th}}', ['place']],
    ['{reason, select, empty {Required.} too-long {Too long.} other {Invalid {name}.}}', ['reason', 'name']],
    ['{count, plural, offset:1 one {you} other {you and # others}}', ['count']],
    ["It''s '{literal}' text", []],
  ])('a valid message lists its placeholders in order of appearance: %s', (pattern, placeholders) => {
    const result = parseIcu(pattern);
    expect(result.error).toBeUndefined();
    expect(result.arguments?.map((a) => a.name)).toEqual(placeholders);
  });

  it.each([
    ['Unclosed {name', 14, "Expected ',' or '}'"],
    ['Stray } brace', 6, "Unmatched '}'"],
    ['{}', 1, 'Expected a placeholder name'],
    ['{n, spellout}', 4, "Unsupported argument type 'spellout'"],
    ['{n, number, ::currency/EUR}', 12, 'Unsupported number style'],
    ['{d, date, yyyy}', 10, "Unsupported date style 'yyyy'"],
    ['{n, plural, one {x}}', 0, "needs an 'other' case"],
    ['{n, plural, single {x} other {y}}', 12, "Unknown plural category 'single'"],
    ['{n, plural, one {x} one {y} other {z}}', 20, "Duplicate case 'one'"],
    ['{s, select, a {x} other {y}', 27, "Expected a case or '}'"],
    ['{s, select, a x other {y}}', 14, "Expected '{'"],
    ['{n, plural, =x {y} other {z}}', 13, "Expected a number after '='"],
  ])('an invalid message reports the reason and position: %s', (pattern, position, reason) => {
    const result = parseIcu(pattern);
    expect(result.message).toBeUndefined();
    expect(result.error?.position).toBe(position);
    expect(result.error?.reason).toContain(reason);
  });

  it('rejects nesting deeper than the limit instead of overflowing the stack', () => {
    const pattern = '{s, select, other {'.repeat(40) + 'x' + '}}'.repeat(40);
    expect(parseIcu(pattern).error?.reason).toContain('Nested deeper than');
  });

  it('treats angle brackets as literal text (no rich-text tags), like the backend', () => {
    expect(parseIcu('<b>{name}</b>').error).toBeUndefined();
    expect(parseIcu('<b>{name}</b>').arguments?.map((a) => a.name)).toEqual(['name']);
  });
});
