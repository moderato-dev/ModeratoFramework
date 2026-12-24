import type { JSX } from 'react';
import type { ExtraProps } from 'react-markdown';
import { Diagram } from '../Mermaid/Diagram.js';
import { CodeBlock } from '../shared/CodeBlock.js';
import { HighlightedCode } from './HighlightedCode.js';
import { textOf } from './text-of.js';

/** A code block, by its language: a diagram, coloured code or plain code. */
export function MarkdownPre({ node }: JSX.IntrinsicElements['pre'] & ExtraProps) {
  const code = node?.children.find((part) => part.type === 'element');
  const text = textOf(code).replace(/\n$/, '');
  const classNames = code?.properties.className;
  const [, language] = /language-(\S+)/.exec(String(classNames ?? '')) ?? [];
  if (language === 'mermaid') {
    return <Diagram source={text} />;
  }
  return language ? (
    <HighlightedCode code={text} language={language} />
  ) : (
    <CodeBlock>{text}</CodeBlock>
  );
}
