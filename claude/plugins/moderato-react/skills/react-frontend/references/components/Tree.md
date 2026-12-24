# Tree

<!-- Generated from src/web/packages/ui-contracts/src/data/Tree/Tree.contract.ts: node scripts/component-docs.mjs -->

Things inside things that open and close: folders, a knowledge base, permissions per module. One level: `Table`, or a `Checkbox` per choice.

```tsx
import { Tree } from '@moderato-dev/ui-contracts/components';

<Tree aria-label="Files" nodes={folders} defaultExpandedIds={open} />

<Tree aria-label="Files" nodes={folders} />
```

## Behaviour

- Keyboard: Up and Down move; Right opens a group, Left closes it or goes to its parent; Home and End the first or last; letters jump to a label; Space or Enter chooses.
- Accessibility: A `treegrid` named by `aria-label`, one tab stop; every row tells its level, position and whether it is open.
- `multiple` shows checkboxes: a group chooses everything under it and shows a dash when only a part is chosen.
- Without `selectionMode` a click on a group opens or closes it.
- `isVirtualized` draws only the visible rows, in an area of fixed height that scrolls.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`aria-label` (required)|`string`||Accessible name of the tree.|
|`nodes` (required)|`readonly TreeNode[]`||The items of the first level. Keep the same array between renders: a new one is read again completely.|
|`expandedIds`|`ReadonlySet<string>`||Ids of the open groups: controlled. Without it the tree keeps them itself.|
|`defaultExpandedIds`|`ReadonlySet<string>`||Groups that are open at the start, when `expandedIds` is not given.|
|`selectionMode`|`'none' \| 'single' \| 'multiple'`|`'none'`|`single`: one item or group, e.g. the page to show. `multiple`: checkboxes.|
|`selectedIds`|`ReadonlySet<string>`||Ids of what is chosen: controlled. With `multiple` only items without children; a group follows from them.|
|`isVirtualized`|`boolean`|`false`|For trees that can show more than about 200 rows at once; a long label is cut off instead of wrapped.|
|`emptyState`|`ReactNode`||Shown when `nodes` is empty: an `EmptyState`.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|

## Events

|Name|Type|Default|What|
|-|-|-|-|
|`onExpandedChange`|`(ids: ReadonlySet<string>) => void`||The user opened or closed a group; gets the ids of all open groups.|
|`onSelectionChange`|`(ids: ReadonlySet<string>) => void`||The user changed the selection; gets all chosen ids, in the form of `selectedIds`.|

## Types

```ts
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
```
