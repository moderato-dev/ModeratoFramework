import { describe, expect, it } from 'vitest';

import { languageOfFile, localeFiles } from '../src/index.js';

describe('localeFiles', () => {
  it('keys each loader by the language in its file name', () => {
    const nl = () => ({});
    const be = () => ({});

    expect(localeFiles({ './locales/nl.json': nl, './locales/nl-BE.json': be })).toEqual({
      nl,
      'nl-BE': be,
    });
  });

  it('says which file is no language', () => {
    expect(() => localeFiles({ './locales/messages.gen.json': () => ({}) })).toThrow(
      /messages\.gen\.json' is no locale file/,
    );
    expect(() => languageOfFile('./locales/Readme.md')).toThrow(/no locale file/);
  });
});
