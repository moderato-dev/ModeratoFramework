import { use, type JSX } from 'react';
import type { ExtraProps } from 'react-markdown';
import { TaskLabelContext } from './task-label.js';

export function MarkdownCheckbox({ checked }: JSX.IntrinsicElements['input'] & ExtraProps) {
  return (
    <input type="checkbox" checked={checked} disabled aria-labelledby={use(TaskLabelContext)} />
  );
}
