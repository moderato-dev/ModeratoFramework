import { unboundComponent } from '@moderato-dev/ui-contracts';
import type { ComponentType } from 'react';
import type { MarkdownProps } from './Markdown/Markdown.contract.js';
import type { MarkdownEditorProps } from './MarkdownEditor/MarkdownEditor.contract.js';
import type { MermaidProps } from './Mermaid/Mermaid.contract.js';

export const Markdown: ComponentType<MarkdownProps> = unboundComponent('Markdown');
export const MarkdownEditor: ComponentType<MarkdownEditorProps> =
  unboundComponent('MarkdownEditor');
export const Mermaid: ComponentType<MermaidProps> = unboundComponent('Mermaid');
