# TemplateField

<!-- Generated from src/web/packages/ui-markdown-contracts/src/TemplateField/TemplateField.contract.ts: node scripts/component-docs.mjs -->

Field to write a text with fields of the app in it (`{{ order.number }}`), as a mail: it helps to choose the fields and keeps every character as written. Text without fields: `MarkdownEditor` or `TextField`.

```tsx
import { TemplateField } from '@moderato-dev/ui-markdown-contracts/components';

<TemplateField
  name="body"
  label={props.rows ? 'Text' : 'Subject'}
  description="Type {{ to choose a field."
  value={value}
  onChange={setValue}
  fields={fields}
  {...(props.rows ? { rows: props.rows, blocks } : {})}
  {...(props.error ? { error: props.error } : {})}
  {...(props.isReadOnly ? { isReadOnly: true } : {})}
/>
```

## Behaviour

- Keyboard: Typing `{{` opens the list of fields, or the button above the text; Arrow Up and Arrow Down choose, Enter or Tab inserts, Escape closes the list. Without the list all keys work as in a text field.
- Accessibility: A native text box named by the label; the fields are a listbox linked with `aria-controls` and `aria-activedescendant`, the number of fields found is announced.
- The text is never rewritten: Markdown, fields and blocks stay as typed. The server checks the text.
- The list also opens after `{% if` and `{% for item in`, where only the name is inserted.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`value` (required)|`string`||The text; empty is `''`.|
|`fields` (required)|`readonly TemplateFieldOption[]`||The fields to choose from.|
|`blocks`|`readonly TemplateBlockOption[]`||Ready pieces of text, each a button above the field.|
|`rows`|`number`||Height in lines; without it the text is one line, as a subject.|
|`maxLength`|`number`||Most characters the user can type.|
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
|`onChange` (required)|`(value: string) => void`||The user changed the text, or inserted a field or block.|
|`onBlur`|`() => void`||The user left the field: the moment to validate it.|

## Types

```ts
/** A field of the model the text can use. */
export interface TemplateFieldOption {
  /** The name in the text: `order.number`, written as `{{ order.number }}`. */
  name: string;
  /** Short help behind the name, as its type. */
  description?: string;
  /** What is inserted instead of `{{ name }}`, as a loop for a list. */
  text?: string;
}

/** A ready piece of text with a button above the field. */
export interface TemplateBlockOption {
  /** Text of the button; an action ("Add a button"). */
  label: string;
  /** What is inserted, on lines of its own. */
  text: string;
}
```
