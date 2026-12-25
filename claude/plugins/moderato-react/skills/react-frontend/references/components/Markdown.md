# Markdown

<!-- Generated from src/web/packages/ui-markdown-contracts/src/Markdown/Markdown.contract.ts: node scripts/component-docs.mjs -->

Text that a user or an AI wrote in Markdown (an article, a description), shown with headings, lists, tables, code and diagrams. A text of the app itself: `Text`.

```tsx
import { Markdown } from '@moderato-dev/ui-markdown-contracts/components';

<Markdown text={article} />

<Markdown text={gfm} />
```

## Behaviour

- Keyboard: Tab goes to the links, and to wide tables and code blocks, which scroll with the arrow keys.
- Accessibility: Headings start at `topHeadingLevel`, so the text fits under the headings of the page; a task takes its own text as the name of its checkbox.
- Safe for text of anyone: HTML in it is shown as text, and a link with another protocol than http, https, mailto or tel is plain text.
- GitHub Flavored Markdown: tables, task lists (read-only), strikethrough, plain web addresses, footnotes.
- A link to a path of the app (`/orders/42`) navigates inside the app; another link is followed by the browser.
- Code gets its colours after the first draw, when the language is known; other code stays plain.
- A code block with the language `mermaid` is drawn as `Mermaid`; give it a name with `accTitle:` in the diagram.
- An image comes from the site its address names; the content security policy of the app decides which sites may be used.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`text` (required)|`string`||The Markdown source.|
|`topHeadingLevel`|`MarkdownHeadingLevel`|`2`|Heading level of `#` in the text; `##` is one lower, down to level 6.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|

## Types

```ts
/** Heading level of Markdown text. */
export type MarkdownHeadingLevel = 1 | 2 | 3 | 4 | 5 | 6;
```
