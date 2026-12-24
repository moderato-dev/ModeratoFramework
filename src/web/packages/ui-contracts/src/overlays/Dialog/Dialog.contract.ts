import type { ReactNode } from 'react';
import type { BaseProps } from '../../base.js';

/**
 * Asks for a decision or a few fields before the user goes on. Extra information: `Popover`; a long form: a page.
 * @keyboard Tab stays inside the dialog; Escape closes it when `isDismissable`.
 * @a11y A modal `dialog` named by `title`; the page behind it cannot be reached.
 * @behaviour Controlled: Escape, the backdrop and the close button only call `onOpenChange(false)`.
 * @behaviour The focus goes into the dialog and returns to the element that opened it.
 */
export interface DialogProps extends BaseProps {
  /** Open or closed. */
  isOpen: boolean;
  /** The user wants to close the dialog; gets `false`. */
  onOpenChange: (isOpen: boolean) => void;
  /** Heading that says what is asked. */
  title: string;
  /** The content; on the page only while open. */
  children: ReactNode;
  /** Action buttons, shown last. */
  actions?: ReactNode;
  /** `alertdialog` for a confirmation that interrupts, e.g. before deleting. @defaultValue `'dialog'` */
  role?: 'dialog' | 'alertdialog';
  /** Escape, the backdrop and a close button close the dialog. @defaultValue `true` */
  isDismissable?: boolean;
}
