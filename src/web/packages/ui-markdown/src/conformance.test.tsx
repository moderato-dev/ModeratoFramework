// @vitest-environment node
import type * as contracts from '@moderato-dev/ui-markdown-contracts/components';
import { globSync, readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import * as implementation from './index.js';

const srcDir = new URL('./', import.meta.url);
const read = (file: string) => readFileSync(new URL(file, srcDir), 'utf8');

describe('The Markdown UI module', () => {
  it('implements every contract', () => {
    const components = implementation satisfies typeof contracts;
    expect(Object.keys(components).sort()).toEqual([
      'HtmlPreview',
      'Markdown',
      'MarkdownEditor',
      'Mermaid',
      'TemplateField',
    ]);
  });

  it('loads the highlighter and Mermaid only when a text needs them', () => {
    const importing = globSync('**/*.{ts,tsx}', { cwd: srcDir }).filter(
      (file) => !file.includes('.test.') && /^import (?!type).*'(shiki|mermaid)/m.test(read(file)),
    );
    expect(importing.sort()).toEqual(['Markdown/highlight.ts', 'Mermaid/draw.ts']);
    const all = globSync('**/*.{ts,tsx}', { cwd: srcDir }).map(read).join('\n');
    expect(all).not.toMatch(/^import (?!type).*'\.\/(highlight|draw)\.js'/m);
  });

  it('loads the editor library only through the lazy chunk of the editor', () => {
    const importing = globSync('**/*.{ts,tsx}', { cwd: srcDir }).filter(
      (file) => !file.includes('.test.') && /^import (?!type).*'@milkdown\//m.test(read(file)),
    );
    expect(importing.sort()).toEqual([
      'MarkdownEditor/EditorSurface.tsx',
      'MarkdownEditor/commands.ts',
      'MarkdownEditor/syncValue.ts',
      'MarkdownEditor/useMilkdown.ts',
    ]);
    expect(read('MarkdownEditor/MarkdownEditor.tsx')).toMatch(
      /lazy\(\(\) => import\('\.\/EditorSurface\.js'\)\)/,
    );
    expect(read('MarkdownEditor/MarkdownEditor.tsx')).not.toMatch(
      /^import (?!type).*EditorSurface/m,
    );
  });

  it.each(globSync('**/*.module.css', { cwd: srcDir }))(
    '%s takes colours and sizes only from tokens',
    (file) => {
      const css = read(file).replace(/\/\*[\s\S]*?\*\//g, '');
      expect(css).not.toMatch(/#[0-9a-f]{3,8}\b|\brgba?\(|\bhsla?\(|\boklch\(/i);
      expect(css).not.toMatch(/\d(px|rem|em)\b/);
    },
  );
});
