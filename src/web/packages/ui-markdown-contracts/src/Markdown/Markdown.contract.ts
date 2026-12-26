import type { BaseProps } from '@moderato-dev/ui-contracts';

/** Heading level of Markdown text. */
export type MarkdownHeadingLevel = 1 | 2 | 3 | 4 | 5 | 6;

/**
 * Text that a user or an AI wrote in Markdown (an article, a description), shown with headings, lists, tables, code and diagrams. A text of the app itself: `Text`.
 * @keyboard Tab goes to the links, and to wide tables and code blocks, which scroll with the arrow keys.
 * @a11y Headings start at `topHeadingLevel`, so the text fits under the headings of the page; a task takes its own text as the name of its checkbox.
 * @behaviour Safe for text of anyone: HTML in it is shown as text, and a link with another protocol than http, https, mailto or tel is plain text.
 * @behaviour GitHub Flavored Markdown: tables, task lists (read-only), strikethrough, plain web addresses, footnotes.
 * @behaviour A link to a path of the app (`/orders/42`) navigates inside the app; another link is followed by the browser.
 * @behaviour Code gets its colours after the first draw, when the language is known; other code stays plain.
 * @behaviour A code block with the language `mermaid` is drawn as `Mermaid`; give it a name with `accTitle:` in the diagram.
 * @behaviour An image comes from the site its address names; the content security policy of the app decides which sites may be used.
 */
export interface MarkdownProps extends BaseProps {
  /** The Markdown source. */
  text: string;
  /** Heading level of `#` in the text; `##` is one lower, down to level 6. @defaultValue `2` */
  topHeadingLevel?: MarkdownHeadingLevel;
}
