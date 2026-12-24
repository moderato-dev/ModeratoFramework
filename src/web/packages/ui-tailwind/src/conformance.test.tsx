// @vitest-environment node
import { contractNames, type UiComponents } from '@moderato-dev/ui-contracts';
import { globSync, readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import * as adapter from './index.js';
import { contrast, valuesOf } from './testing/contrast.js';

const srcDir = new URL('./', import.meta.url);
const stylesheets = globSync('**/*.module.css', { cwd: srcDir });
const families = [
  'actions',
  'fields',
  'form',
  'overlays',
  'navigation',
  'data',
  'feedback',
  'layout',
];
const withoutComments = (css: string) => css.replace(/\/\*[\s\S]*?\*\//g, '');

describe('The Tailwind adapter', () => {
  it('implements every contract', () => {
    const components = adapter satisfies UiComponents;
    expect(Object.keys(components)).toEqual(expect.arrayContaining([...contractNames]));
  });

  describe('component folders', () => {
    it.each(contractNames)('%s sits in a family folder: src/<family>/<Name>/<Name>.tsx', (name) => {
      const [file] = globSync(`*/${name}/${name}.tsx`, { cwd: srcDir });
      expect(families).toContain(file?.split('/')[0]);
    });

    it.each(families)('%s/ holds component folders and its CSS module only', (family) => {
      expect(globSync(`${family}/*.*`, { cwd: srcDir })).toEqual([
        `${family}/${family}.module.css`,
      ]);
    });
  });

  describe('design tokens', () => {
    const theme = withoutComments(
      readFileSync(new URL('./styles/theme.css', import.meta.url), 'utf8'),
    );

    it('give every colour a light and a dark value', () => {
      const colours = [...theme.matchAll(/--color-[\w-]+:\s*([^;]+);/g)].map((m) => m[1]);
      expect(colours.length).toBeGreaterThan(0);
      for (const value of colours) {
        expect(value).toMatch(/^light-dark\(/);
      }
    });

    // WCAG 1.4.3 (text, 4.5) and 1.4.11 (borders and focus, 3), for each background a component puts them on.
    const tones = ['primary', 'danger', 'success', 'warning', 'info'];
    const surfaces = ['surface', 'surface-muted', 'surface-raised'];
    const subtle = tones.map((tone) => `${tone}-subtle`);
    const pairs: readonly (readonly [string, string, number])[] = [
      ...['text', 'text-muted', ...tones].flatMap((colour) =>
        surfaces.map((background) => [colour, background, 4.5] as const),
      ),
      ...tones.map((tone) => [tone, `${tone}-subtle`, 4.5] as const),
      ...[...subtle, 'neutral-subtle'].map((background) => ['text', background, 4.5] as const),
      ...['primary', 'primary-hover', 'danger', 'danger-hover'].map(
        (background) => ['text-inverse', background, 4.5] as const,
      ),
      ...surfaces.map((background) => ['border', background, 3] as const),
      ...[...surfaces, ...subtle].map((background) => ['focus', background, 3] as const),
    ];

    it.each(pairs)(
      '%s is readable on %s, light and dark (at least %d)',
      (colour, background, min) => {
        const [light, dark] = valuesOf(theme, colour);
        const [onLight, onDark] = valuesOf(theme, background);
        expect(contrast(light, onLight)).toBeGreaterThanOrEqual(min);
        expect(contrast(dark, onDark)).toBeGreaterThanOrEqual(min);
      },
    );

    it('follow the system colour scheme unless the shell picked light or dark', () => {
      const flat = theme.replace(/\s+/g, ' ');
      expect(flat).toContain(':root { color-scheme: light dark; }');
      expect(flat).toContain(":root[data-color-scheme='light'] { color-scheme: light; }");
      expect(flat).toContain(":root[data-color-scheme='dark'] { color-scheme: dark; }");
    });
  });

  describe.each(stylesheets)('stylesheet %s', (file) => {
    const css = withoutComments(readFileSync(new URL(file, srcDir), 'utf8'));

    it('takes colours only from tokens', () => {
      expect(css).not.toMatch(/#[0-9a-f]{3,8}\b|\brgba?\(|\bhsla?\(|\boklch\(/i);
    });

    it('takes sizes only from tokens (focus outlines excepted)', () => {
      const lengths = css.match(/-?\d*\.?\d+(px|rem|em)\b/g) ?? [];
      expect(lengths.filter((length) => !['2px', '-2px'].includes(length))).toEqual([]);
    });

    it('names its classes with BEM', () => {
      const classes = [...css.matchAll(/\.([a-zA-Z][\w-]*)/g)].map((m) => m[1]);
      for (const name of classes) {
        expect(name).toMatch(/^[a-z]+(-[a-z]+)*(__[a-z]+(-[a-z]+)*)?(--[a-z0-9]+(-[a-z0-9]+)*)?$/);
      }
    });
  });
});
