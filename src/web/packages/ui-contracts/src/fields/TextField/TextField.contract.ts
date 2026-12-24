import type { FieldBaseProps } from '../field-base.contract.js';

/**
 * Text on one line, or on more lines with `rows`. A number: `NumberField`; a date: `DateField`.
 * @keyboard Enter submits the form; with `rows` it starts a new line.
 * @a11y A native `<input>` or `<textarea>` with a label; description and error are linked with `aria-describedby`.
 * @behaviour Calls `onChange` at every key. The browser shows no messages of its own: the form schema validates.
 */
export interface TextFieldProps extends FieldBaseProps {
  /** The text; empty is `''`. */
  value: string;
  /** The text changed; gets the whole text. */
  onChange: (value: string) => void;
  /** Kind of text: decides the phone keyboard and what the browser fills in. @defaultValue `'text'` */
  type?: 'text' | 'email' | 'tel' | 'url' | 'password' | 'search';
  /** Fewest characters; the form schema refuses less. */
  minLength?: number;
  /** Most characters; typing stops there. */
  maxLength?: number;
  /** Regular expression of the allowed text, one line only; the form schema refuses the rest. */
  pattern?: string;
  /** What the browser may fill in, e.g. `email` or `new-password` (HTML `autocomplete`). */
  autoComplete?: string;
  /** Example of the text; never the label or needed help, it goes away while typing. */
  placeholder?: string;
  /** Shows a field of this many lines. */
  rows?: number;
  /** Phone keyboard when it differs from `type`, e.g. `numeric` for a code. */
  inputMode?: 'text' | 'numeric' | 'decimal' | 'email' | 'tel' | 'url' | 'search' | 'none';
}
