import { CodeBlock } from '../shared/CodeBlock.js';
import { useHighlight } from './use-highlight.js';
import styles from './Markdown.module.css';

export function HighlightedCode({ code, language }: { code: string; language: string }) {
  const lines = useHighlight(code, language);
  return (
    <CodeBlock label={language}>
      {lines
        ? lines.map((tokens, line) => (
            <span key={line}>
              {tokens.map(({ kind, content }, index) => (
                <span key={index} className={kind && styles[`token--${kind}`]}>
                  {content}
                </span>
              ))}
              {line < lines.length - 1 ? '\n' : null}
            </span>
          ))
        : code}
    </CodeBlock>
  );
}
