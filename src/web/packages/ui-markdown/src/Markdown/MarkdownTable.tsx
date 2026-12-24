import type { JSX } from 'react';
import type { ExtraProps } from 'react-markdown';
import { ScrollBox } from '../shared/ScrollBox.js';
import { textOf } from './text-of.js';

/** Named by its column headers: Markdown has no caption. */
export function MarkdownTable({ node, children }: JSX.IntrinsicElements['table'] & ExtraProps) {
  const head = node?.children.find((part) => part.type === 'element');
  const row = head?.children.find((part) => part.type === 'element');
  const columns = row?.children.map(textOf).filter((text) => text.trim() !== '');
  return (
    <ScrollBox label={columns?.join(', ')}>
      <table>{children}</table>
    </ScrollBox>
  );
}
