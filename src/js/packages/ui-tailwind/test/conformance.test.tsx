// @vitest-environment node
import { contractNames } from '@moderato/ui-contracts';
import { readdirSync, readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { tailwindComponents } from '../src/index.js';

const componentsDir = new URL('../src/components/', import.meta.url);
const stylesheets = readdirSync(componentsDir).filter((f) => f.endsWith('.module.css'));
const withoutComments = (css: string) => css.replace(/\/\*[\s\S]*?\*\//g, '');

describe('The Tailwind adapter', () => {
  it('implements every contract', () => {
    expect(Object.keys(tailwindComponents).sort()).toEqual([...contractNames].sort());
  });

  describe.each(stylesheets)('stylesheet %s', (file) => {
    const css = withoutComments(readFileSync(new URL(file, componentsDir), 'utf8'));

    it('takes colours only from tokens', () => {
      expect(css).not.toMatch(/#[0-9a-f]{3,8}\b|\brgba?\(|\bhsla?\(|\boklch\(/i);
    });

    it('takes sizes only from tokens (focus outlines excepted)', () => {
      const lengths = css.match(/-?\d*\.?\d+(px|rem|em)\b/g) ?? [];
      expect(lengths.filter((length) => !['2px', '-2px'].includes(length))).toEqual([]);
    });

    it('names its classes with BEM', () => {
      const classes = [...css.matchAll(/\.([a-zA-Z][\w-]*)/g)].map((m) => m[1]);
      for (const name of classes)
        expect(name).toMatch(/^[a-z]+(-[a-z]+)*(__[a-z]+(-[a-z]+)*)?(--[a-z0-9]+(-[a-z0-9]+)*)?$/);
    });
  });
});
