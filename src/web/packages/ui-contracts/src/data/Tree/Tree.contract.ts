import type { ReactNode } from 'react';
import type { BaseProps } from '../../base.js';

/** One item of a tree; with `children` it is a group. */
export interface TreeNode {
  /** Unique in the whole tree; selection and expansion refer to it. */
  id: string;
  /** The translated name; typing letters jumps to it. */
  label: string;
  /** Short extra content at the end of the row: a count, a `StatusBadge`. Nothing interactive. */
  detail?: ReactNode;
  /** The items under it, in the order shown. None or empty: a plain item. */
  children?: readonly TreeNode[];
  /** Visible, but it and everything under it cannot be chosen; it still opens. @defaultValue `false` */
  isDisabled?: boolean;
}

/**
 * Things inside things that open and close: folders, a knowledge base, permissions per module. One level: `Table`, or a `Checkbox` per choice.
 * @keyboard Up and Down move; Right opens a group, Left closes it or goes to its parent; Home and End the first or last; letters jump to a label; Space or Enter chooses.
 * @a11y A `treegrid` named by `aria-label`, one tab stop; every row tells its level, position and whether it is open.
 * @behaviour `multiple` shows checkboxes: a group chooses everything under it and shows a dash when only a part is chosen.
 * @behaviour Without `selectionMode` a click on a group opens or closes it.
 * @behaviour `isVirtualized` draws only the visible rows, in an area of fixed height that scrolls.
 */
export interface TreeProps extends BaseProps {
  /** Accessible name of the tree. */
  'aria-label': string;
  /** The items of the first level. Keep the same array between renders: a new one is read again completely. */
  nodes: readonly TreeNode[];
  /** Ids of the open groups: controlled. Without it the tree keeps them itself. */
  expandedIds?: ReadonlySet<string>;
  /** Groups that are open at the start, when `expandedIds` is not given. */
  defaultExpandedIds?: ReadonlySet<string>;
  /** The user opened or closed a group; gets the ids of all open groups. */
  onExpandedChange?: (ids: ReadonlySet<string>) => void;
  /** `single`: one item or group, e.g. the page to show. `multiple`: checkboxes. @defaultValue `'none'` */
  selectionMode?: 'none' | 'single' | 'multiple';
  /** Ids of what is chosen: controlled. With `multiple` only items without children; a group follows from them. */
  selectedIds?: ReadonlySet<string>;
  /** The user changed the selection; gets all chosen ids, in the form of `selectedIds`. */
  onSelectionChange?: (ids: ReadonlySet<string>) => void;
  /** For trees that can show more than about 200 rows at once; a long label is cut off instead of wrapped. @defaultValue `false` */
  isVirtualized?: boolean;
  /** Shown when `nodes` is empty: an `EmptyState`. */
  emptyState?: ReactNode;
}
