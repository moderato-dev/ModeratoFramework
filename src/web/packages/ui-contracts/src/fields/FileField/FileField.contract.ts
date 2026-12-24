import type { FieldBaseProps } from '../field-base.contract.js';

/** How far one chosen file is. */
export type FileFieldState = 'uploading' | 'checking' | 'ready' | 'failed';

/** One chosen file. */
export interface FileFieldItem {
  /** Tells the files apart; comes back in `onRemove` and `onRetry`. */
  id: string;
  /** File name with its extension. */
  name: string;
  /** Size in bytes. */
  size: number;
  /** How far it is: sending, waiting for the virus check, usable, or refused. */
  state: FileFieldState;
  /** How much is sent, from 0 to 100; only while `uploading`. */
  progress?: number;
  /** Translated reason of a `failed` file. */
  error?: string;
  /** Whether trying again can help; shows the button for `onRetry`. @defaultValue `false` */
  canRetry?: boolean;
  /** Address of a small image of the file; without one its type is shown (`PDF`). */
  previewUrl?: string;
}

/**
 * Choose files from the device or drop them, and see how far each one is. In a form: `FileUploadField` of the shell, which uploads them too. Files that are already saved: `FileList`.
 * @keyboard Tab reaches the field and the buttons of each file; Enter or Space on the field opens the file picker of the device.
 * @a11y A native file input with a visible label; the limits, the description and the error belong to it. A change of state is announced, the percentage is not.
 * @behaviour Holds no files itself: it reports what is chosen or dropped, and shows `files`.
 * @behaviour Reports every file, also one that `types` or `maxSize` do not allow: dropping skips the filter of the picker, so the caller checks.
 */
export interface FileFieldProps extends FieldBaseProps {
  /** The chosen files, in the order to show them. */
  files: readonly FileFieldItem[];
  /** The user chose or dropped files; one at most without `allowsMultiple`. */
  onSelect: (files: File[]) => void;
  /** The user takes a file away, or stops its upload. */
  onRemove: (id: string) => void;
  /** The user wants to try a failed file again. */
  onRetry?: (id: string) => void;
  /** Extensions without a dot (`['pdf', 'png']`): shown as a hint and offered by the picker. */
  types?: readonly string[];
  /** Largest file in bytes, shown as a hint. */
  maxSize?: number;
  /** Whether more than one file can be chosen. @defaultValue `false` */
  allowsMultiple?: boolean;
}
