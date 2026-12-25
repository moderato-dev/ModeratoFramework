import { unboundComponent } from '@moderato-dev/ui-contracts';
import type { ComponentType } from 'react';
import type { HtmlPreviewProps } from './HtmlPreview/HtmlPreview.contract.js';
import type { MarkdownProps } from './Markdown/Markdown.contract.js';
import type { MarkdownEditorProps } from './MarkdownEditor/MarkdownEditor.contract.js';
import type { MermaidProps } from './Mermaid/Mermaid.contract.js';
import type { TemplateFieldProps } from './TemplateField/TemplateField.contract.js';

export const HtmlPreview: ComponentType<HtmlPreviewProps> = unboundComponent('HtmlPreview');
export const Markdown: ComponentType<MarkdownProps> = unboundComponent('Markdown');
export const MarkdownEditor: ComponentType<MarkdownEditorProps> =
  unboundComponent('MarkdownEditor');
export const Mermaid: ComponentType<MermaidProps> = unboundComponent('Mermaid');
export const TemplateField: ComponentType<TemplateFieldProps> = unboundComponent('TemplateField');
