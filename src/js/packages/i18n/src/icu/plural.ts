import type { PluralCategory } from './ast.js';

/**
 * Port of Moderato.Localization `PluralRules`: cardinal en, nl, de (and any other language) `one` = integer 1
 * without visible decimals; fr `one` = 0 ≤ n < 2, `many` = non-zero multiple of 1 000 000. Ordinal: en one/two/few;
 * fr one = 1; others `other` only. The number is rounded to the 3 decimals that are displayed.
 */
export function selectPluralCategory(locale: string, absolute: number, isOrdinal: boolean): PluralCategory {
  const language = (locale.split(/[-_]/)[0] ?? '').toLowerCase();
  const displayed = Math.round(absolute * 1000) / 1000;
  const text = String(displayed);
  const visibleDecimals = text.includes('.') ? (text.split('.')[1]?.length ?? 0) : 0;
  const integer = Math.trunc(displayed);
  if (isOrdinal) {
    if (visibleDecimals !== 0) return 'other';
    const mod10 = integer % 10;
    const mod100 = integer % 100;
    if (language === 'en') {
      if (mod10 === 1 && mod100 !== 11) return 'one';
      if (mod10 === 2 && mod100 !== 12) return 'two';
      if (mod10 === 3 && mod100 !== 13) return 'few';
    }
    if (language === 'fr' && integer === 1) return 'one';
    return 'other';
  }
  if (language === 'fr') {
    if (integer === 0 || integer === 1) return 'one';
    if (visibleDecimals === 0 && integer !== 0 && integer % 1_000_000 === 0) return 'many';
    return 'other';
  }
  return integer === 1 && visibleDecimals === 0 ? 'one' : 'other';
}
