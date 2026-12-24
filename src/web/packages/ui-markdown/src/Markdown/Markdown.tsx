import type { MarkdownProps } from '@moderato-dev/ui-markdown-contracts';
import { useId, useMemo } from 'react';
import ReactMarkdown, { type Components, type Options } from 'react-markdown';
import remarkGfm from 'remark-gfm';
import styles from './Markdown.module.css';
import { MarkdownCheckbox } from './MarkdownCheckbox.js';
import { MarkdownHeading } from './MarkdownHeading.js';
import { MarkdownImage } from './MarkdownImage.js';
import { MarkdownLink } from './MarkdownLink.js';
import { MarkdownListItem } from './MarkdownListItem.js';
import { MarkdownPre } from './MarkdownPre.js';
import { MarkdownTable } from './MarkdownTable.js';
import { safeUrl } from './safe-url.js';
import { shiftHeadings } from './shift-headings.js';

const footnotesTitle = 'footnotes-title';

const components = {
  h1: MarkdownHeading,
  h2: MarkdownHeading,
  h3: MarkdownHeading,
  h4: MarkdownHeading,
  h5: MarkdownHeading,
  h6: MarkdownHeading,
  a: MarkdownLink,
  img: MarkdownImage,
  input: MarkdownCheckbox,
  li: MarkdownListItem,
  pre: MarkdownPre,
  table: MarkdownTable,
  [footnotesTitle]: () => null,
} as Components;

const remarkPlugins = [remarkGfm];

/** `react-markdown` without raw HTML; every element is styled by the design tokens or is a component of the base contracts. */
export function Markdown({ text, topHeadingLevel = 2, testId }: MarkdownProps) {
  const id = useId();
  const options = useMemo<Options>(
    () => ({
      rehypePlugins: [[shiftHeadings, topHeadingLevel - 1]],
      remarkRehypeOptions: {
        clobberPrefix: `${id}-`,
        // The default title and link names are English: a line above the notes and an arrow need no translation.
        footnoteLabelTagName: footnotesTitle,
        footnoteBackContent: (reference) => `↩ ${reference + 1}`,
      },
    }),
    [id, topHeadingLevel],
  );
  return (
    <div className={styles.markdown} data-testid={testId}>
      <ReactMarkdown
        {...options}
        remarkPlugins={remarkPlugins}
        components={components}
        urlTransform={safeUrl}
      >
        {text}
      </ReactMarkdown>
    </div>
  );
}
