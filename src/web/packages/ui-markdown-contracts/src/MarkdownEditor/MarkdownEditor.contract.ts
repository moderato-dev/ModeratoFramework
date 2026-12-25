import type { FieldBaseProps } from '@moderato-dev/ui-contracts';

/**
 * Field to write a text in Markdown without knowing Markdown: bold, lists, links and tables with a toolbar; the Markdown is what is stored. Show a stored text: `Markdown`; plain text: `TextField`.
 * @keyboard Tab goes into the editor, the toolbar buttons and the checkboxes of a task list, and leaves it again (it never types a tab); Space ticks a task; the usual shortcuts work (Ctrl+B bold, Ctrl+I italic, Ctrl+Z undo).
 * @a11y The editor is a multi-line text box named by the label; description and error are linked with `aria-describedby`; the toolbar is a named group of buttons with a name each.
 * @behaviour `onChange` gets the whole Markdown text, only after the user changed something: opening a text and leaving it never rewrites it. A change of `value` from outside replaces the content.
 * @behaviour After an edit the text may be written slightly differently with the same meaning (`*` becomes `\*`, table spacing); a header between `---` lines (front matter) is kept.
 * @behaviour Safe for text of anyone: HTML in it stays text. The editor loads only when a page shows it.
 */
export interface MarkdownEditorProps extends FieldBaseProps {
  /** The Markdown text; empty is `''`. */
  value: string;
  /** The user changed the text; gets the whole Markdown text. */
  onChange: (value: string) => void;
  /** Example of the text; never the label or needed help, it goes away while typing. */
  placeholder?: string;
}
