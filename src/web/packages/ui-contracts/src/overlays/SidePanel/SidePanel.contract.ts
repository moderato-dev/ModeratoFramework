import type { ReactNode } from 'react';
import type { BaseProps } from '../../base.js';

/**
 * Details of one thing beside the list or page it comes from. A decision: `Dialog`; details that need the whole page: a page.
 * @keyboard Escape in the panel closes it. Modal: Tab stays inside the panel. Not modal: Tab goes through `main` and the panel.
 * @a11y Named by `title`. Not modal: a `region`; a new title is announced. Modal: a `dialog`, `main` cannot be reached.
 * @behaviour Not modal: `main` and the panel are side by side and both stay usable; on a narrow screen the panel comes below.
 * @behaviour Modal: `main` is dimmed and a click outside the panel closes it.
 * @behaviour A long word in the title wraps.
 * @behaviour Controlled: Escape, the close button and a click outside only call `onOpenChange(false)`.
 * @behaviour The focus goes into the panel when the user opens it and returns on closing to where it was, or to the record chosen last. A not modal panel that is open from the start (a deep link) leaves the focus alone.
 */
export interface SidePanelProps extends BaseProps {
  /** Open or closed. Keep it in the URL with `useSidePanel` of the shell, so a link opens the panel too. */
  isOpen: boolean;
  /** The user wants to close the panel; gets `false`. */
  onOpenChange: (isOpen: boolean) => void;
  /** Heading of the panel: the name of the thing shown. */
  title: string;
  /** The list or page the panel belongs to; always shown. */
  main: ReactNode;
  /** Content of the panel; on the page only while open. */
  children: ReactNode;
  /** Action buttons, shown last in the panel. */
  actions?: ReactNode;
  /** `true` when the user must finish or close the panel first, e.g. to edit; `false` to walk through a list. @defaultValue `false` */
  isModal?: boolean;
}
