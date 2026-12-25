# HtmlPreview

<!-- Generated from src/web/packages/ui-markdown-contracts/src/HtmlPreview/HtmlPreview.contract.ts: node scripts/component-docs.mjs -->

Shows a whole HTML document as its reader gets it, as a mail before it is sent. Text of the app itself: `Markdown`.

```tsx
import { HtmlPreview } from '@moderato-dev/ui-markdown-contracts/components';

<HtmlPreview title="Preview of the mail" html={html} />
```

## Behaviour

- Keyboard: Tab goes into the frame to scroll it, and on to the next control.
- Accessibility: A frame named by `title`; its content is read as a document of its own.
- Safe for HTML of anyone: scripts, forms and links in it do not work, and its styles stay inside.
- Images from other addresses may stay away: the content rules of the app count in the preview too.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`title` (required)|`string`||Name of the frame for a screen reader: "Preview of the mail".|
|`html` (required)|`string`||The whole HTML document.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|
