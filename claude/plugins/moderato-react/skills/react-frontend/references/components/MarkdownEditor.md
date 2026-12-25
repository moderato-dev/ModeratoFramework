# MarkdownEditor

<!-- Generated from src/web/packages/ui-markdown-contracts/src/MarkdownEditor/MarkdownEditor.contract.ts: node scripts/component-docs.mjs -->

Field to write a text in Markdown without knowing Markdown: bold, lists, links and tables with a toolbar; the Markdown is what is stored. Show a stored text: `Markdown`; plain text: `TextField`.

```tsx
import { MarkdownEditor } from '@moderato-dev/ui-markdown-contracts/components';

<MarkdownEditor
  name="rules"
  label="Refund rules"
  description="Shown to the buyer on the order page."
  value={value}
  onChange={setValue}
  {...(props.error ? { error: props.error } : {})}
  {...(props.isReadOnly ? { isReadOnly: true } : {})}
  {...(props.placeholder ? { placeholder: props.placeholder } : {})}
/>
```

## Behaviour

- Keyboard: Tab goes into the editor, the toolbar buttons and the checkboxes of a task list, and leaves it again (it never types a tab); Space ticks a task; the usual shortcuts work (Ctrl+B bold, Ctrl+I italic, Ctrl+Z undo).
- Accessibility: The editor is a multi-line text box named by the label; description and error are linked with `aria-describedby`; the toolbar is a named group of buttons with a name each.
- `onChange` gets the whole Markdown text, only after the user changed something: opening a text and leaving it never rewrites it. A change of `value` from outside replaces the content.
- After an edit the text may be written slightly differently with the same meaning (`*` becomes `\*`, table spacing); a header between `---` lines (front matter) is kept.
- Safe for text of anyone: HTML in it stays text. The editor loads only when a page shows it.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`value` (required)|`string`||The Markdown text; empty is `''`.|
|`placeholder`|`string`||Example of the text; never the label or needed help, it goes away while typing.|
|`name` (required)|`string`||Name in the form; also used for the `id` and the link from the `ErrorSummary`.|
|`label` (required)|`string`||Text above or next to the field, always visible.|
|`description`|`string`||Help that stays visible below the field.|
|`error`|`string \| undefined`||Translated error below the field; sets `aria-invalid`.|
|`isRequired`|`boolean`|`false`|Marks the field as required; the form schema does the check.|
|`isDisabled`|`boolean`|`false`|Cannot be used now.|
|`isReadOnly`|`boolean`|`false`|Shows a value that can be read and copied, not changed.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|

## Events

|Name|Type|Default|What|
|-|-|-|-|
|`onChange` (required)|`(value: string) => void`||The user changed the text; gets the whole Markdown text.|
|`onBlur`|`() => void`||The user left the field: the moment to validate it.|
