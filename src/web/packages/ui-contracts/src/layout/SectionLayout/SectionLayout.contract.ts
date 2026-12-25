import type { ReactNode } from 'react';
import type { BaseProps } from '../../base.js';

/** One section in the list. */
export interface SectionItem {
  /** Unique in the list; ends the test id of its link (`<testId>-<id>`). */
  id: string;
  /** Name of the section. */
  label: string;
  /** One line below the name: what the user finds there. */
  description?: string;
  /** App path of the section. */
  to: string;
}

/**
 * A list of sections with the open one beside it, each section a page with its own address: settings. Parts of one page: `Tabs`; details of a record: `SidePanel`.
 * @keyboard Tab goes through the links of the list, then the open section; Enter opens a section.
 * @a11y The list is a navigation named by `label`; the open section has `aria-current="page"`.
 * @behaviour On a narrow screen: the list alone, or the open section alone with a link back to the list.
 * @behaviour Follows its own width, not that of the window.
 */
export interface SectionLayoutProps extends BaseProps {
  /** Name of the list; also the text of the link back. */
  label: string;
  /** The sections, in the order they are shown. */
  items: readonly SectionItem[];
  /** `id` of the open section; none: only the list is open. */
  currentId?: string | undefined;
  /** App path of the list alone, for the way back on a narrow screen. */
  listTo: string;
  /** Content of the open section; without one, a hint beside the list that a narrow screen does not show. */
  children: ReactNode;
}
