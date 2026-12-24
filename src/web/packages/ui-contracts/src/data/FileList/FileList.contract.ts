import type { BaseProps } from '../../base.js';

/** One saved file. */
export interface FileListItem {
  /** ID of the file; comes back in `onRemove`. */
  id: string;
  /** File name with its extension. */
  name: string;
  /** Size in bytes. */
  size: number;
  /** Where the browser downloads it: the endpoint of the module that owns the file. */
  downloadUrl: string;
  /** Address of a small image of the file; without one its type is shown (`PDF`). */
  previewUrl?: string;
}

/**
 * Files that are saved, with name, size, small image and download. To add files: `FileField`; nothing yet: `EmptyState`.
 * @keyboard Tab reaches the name of each file, which downloads it, and its remove button.
 * @a11y A list with a name; each file is a link with its name, the small image is decoration.
 * @behaviour Downloads through a normal link: the user stays on the page, and the server checks the access on every click.
 */
export interface FileListProps extends BaseProps {
  /** What these files are, for screen readers: "Attachments". */
  label: string;
  /** The files, in the order to show them. */
  files: readonly FileListItem[];
  /** Shows a remove button on each file; the caller asks for confirmation and deletes it. */
  onRemove?: (id: string) => void;
}
