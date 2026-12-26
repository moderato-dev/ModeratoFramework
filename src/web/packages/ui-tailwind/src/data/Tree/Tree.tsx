import type { TreeNode, TreeProps } from '@moderato-dev/ui-contracts';
import { useMemo } from 'react';
import {
  Collection,
  ListLayout,
  Tree as AriaTree,
  TreeItem,
  TreeItemContent,
  Virtualizer,
  type Selection,
} from 'react-aria-components';
import { cx } from '../../shared/shared.js';
import styles from '../data.module.css';
import { checkedRows, indexTree, selectionAfter } from './tree-selection.js';
import { useAfterMousePress } from './useAfterMousePress.js';
import { PartIdsContext, TreeRow } from './TreeRow.js';

const rowHeightRem = 2.5;
const defaultRootFontPx = 16;

const nothing: ReadonlySet<string> = new Set();
const idsOf = (keys: Iterable<string | number>): Set<string> => new Set([...keys].map(String));

// The virtualizer counts in pixels; the rows are 2.5rem high, also when the user enlarges the text.
const rowSize = (): number =>
  rowHeightRem *
  (Number.parseFloat(getComputedStyle(document.documentElement).fontSize) || defaultRootFontPx);

/** React Aria Tree, in its Virtualizer when `isVirtualized`. React Aria selects rows one by one; groups follow here. */
export function Tree({
  nodes,
  expandedIds,
  defaultExpandedIds,
  onExpandedChange,
  selectionMode = 'none',
  selectedIds = nothing,
  onSelectionChange,
  isVirtualized = false,
  emptyState,
  testId,
  ...aria
}: TreeProps) {
  const tree = useMemo(() => indexTree(nodes), [nodes]);
  const isMultiple = selectionMode === 'multiple';
  const { checkedIds, partIds } = useMemo(
    () =>
      isMultiple ? checkedRows(tree, selectedIds) : { checkedIds: selectedIds, partIds: nothing },
    [isMultiple, tree, selectedIds],
  );
  const { onPointerDownCapture, afterPress } = useAfterMousePress();
  const onSelection = (keys: Selection): void => {
    const next = keys === 'all' ? keys : idsOf(keys);
    afterPress(() => {
      onSelectionChange?.(
        isMultiple || next === 'all' ? selectionAfter(tree, selectedIds, checkedIds, next) : next,
      );
    });
  };
  const renderItem = (node: TreeNode) => (
    <TreeItem
      id={node.id}
      textValue={node.label}
      className={cx(
        styles['tree__row'],
        isVirtualized && styles['tree__row--virtual'],
        tree.disabledIds.has(node.id) && styles['tree__row--disabled'],
      )}
      data-testid={testId && `${testId}-${node.id}`}
    >
      <TreeItemContent>
        {(row) => (
          <TreeRow node={node} row={row} testId={testId && `${testId}-${node.id}-toggle`} />
        )}
      </TreeItemContent>
      {node.children?.length ? <Collection items={node.children}>{renderItem}</Collection> : null}
    </TreeItem>
  );
  const treegrid = (
    <PartIdsContext value={partIds}>
      <AriaTree
        aria-label={aria['aria-label']}
        className={cx(styles.tree, isVirtualized && styles['tree--virtual'])}
        data-testid={testId}
        items={nodes}
        {...(expandedIds ? { expandedKeys: expandedIds } : {})}
        {...(defaultExpandedIds ? { defaultExpandedKeys: defaultExpandedIds } : {})}
        {...(onExpandedChange
          ? {
              onExpandedChange: (keys) => {
                onExpandedChange(idsOf(keys));
              },
            }
          : {})}
        selectionMode={selectionMode}
        selectedKeys={checkedIds}
        onSelectionChange={onSelection}
        onPointerDownCapture={onPointerDownCapture}
        disallowEmptySelection={selectionMode === 'single'}
        escapeKeyBehavior="none"
        disabledKeys={tree.disabledIds}
        disabledBehavior="selection"
        renderEmptyState={() => emptyState}
      >
        {renderItem}
      </AriaTree>
    </PartIdsContext>
  );
  return isVirtualized ? (
    <Virtualizer layout={ListLayout} layoutOptions={{ rowSize: rowSize() }}>
      {treegrid}
    </Virtualizer>
  ) : (
    treegrid
  );
}
