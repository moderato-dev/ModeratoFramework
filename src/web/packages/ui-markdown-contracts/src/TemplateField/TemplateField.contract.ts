import type { FieldBaseProps } from '@moderato-dev/ui-contracts';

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

/**
 * Field to write a text with fields of the app in it (`{{ order.number }}`), as a mail: it helps to choose the fields and keeps every character as written. Text without fields: `MarkdownEditor` or `TextField`.
 * @keyboard Typing `{{` opens the list of fields, or the button above the text; Arrow Up and Arrow Down choose, Enter or Tab inserts, Escape closes the list. Without the list all keys work as in a text field.
 * @a11y A native text box named by the label; the fields are a listbox linked with `aria-controls` and `aria-activedescendant`, the number of fields found is announced.
 * @behaviour The text is never rewritten: Markdown, fields and blocks stay as typed. The server checks the text.
 * @behaviour The list also opens after `{% if` and `{% for item in`, where only the name is inserted.
 */
export interface TemplateFieldProps extends FieldBaseProps {
  /** The text; empty is `''`. */
  value: string;
  /** The user changed the text, or inserted a field or block. */
  onChange: (value: string) => void;
  /** The fields to choose from. */
  fields: readonly TemplateFieldOption[];
  /** Ready pieces of text, each a button above the field. */
  blocks?: readonly TemplateBlockOption[];
  /** Height in lines; without it the text is one line, as a subject. */
  rows?: number;
  /** Most characters the user can type. */
  maxLength?: number;
}
