import type { ReactNode } from 'react';
import type { BaseProps } from '../../base.js';

/** One tab with its content. */
export interface TabItem {
  /** Unique in the tabs; `selectedId` refers to it. */
  id: string;
  /** Text on the tab. */
  label: string;
  /** Shown while the tab is chosen. */
  content: ReactNode;
  /** Visible, but cannot be chosen. @defaultValue `false` */
  isDisabled?: boolean;
}

/**
 * Parts of one page of which the user sees one at a time. Other pages: `Link`.
 * @keyboard Left and Right choose the previous or next tab; Home and End the first or last; Tab goes to the content.
 * @a11y A `tablist` named by `aria-label`; each panel is named by its tab.
 * @behaviour Only the chosen content is on the page. Without `selectedId` it starts at the first tab and keeps the choice itself.
 */
export interface TabsProps extends BaseProps {
  /** Accessible name of the row of tabs. */
  'aria-label': string;
  /** The tabs, in the order shown. */
  tabs: readonly TabItem[];
  /** `id` of the chosen tab: controlled, keep it in the URL. */
  selectedId?: string;
  /** The user chose another tab; gets its `id`. */
  onSelectionChange?: (id: string) => void;
}
