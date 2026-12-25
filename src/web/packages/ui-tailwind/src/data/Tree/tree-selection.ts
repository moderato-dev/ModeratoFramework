import type { TreeNode } from '@moderato-dev/ui-contracts';

type Ids = ReadonlySet<string>;

/** The nodes of a tree by id; `isDisabled` counts for everything under a node. */
export interface TreeIndex {
  roots: readonly TreeNode[];
  byId: ReadonlyMap<string, TreeNode>;
  disabledIds: Ids;
}

const isGroup = (node: TreeNode): boolean => (node.children?.length ?? 0) > 0;

export function indexTree(roots: readonly TreeNode[]): TreeIndex {
  const byId = new Map<string, TreeNode>();
  const disabledIds = new Set<string>();
  const add = (nodes: readonly TreeNode[], isParentDisabled: boolean): void => {
    for (const node of nodes) {
      const isDisabled = isParentDisabled || node.isDisabled === true;
      byId.set(node.id, node);
      if (isDisabled) {
        disabledIds.add(node.id);
      }
      add(node.children ?? [], isDisabled);
    }
  };
  add(roots, false);
  return { roots, byId, disabledIds };
}

/** The checked rows: the chosen items and the groups of which every item is chosen; `partIds`: groups with only some. */
export function checkedRows(tree: TreeIndex, selectedIds: Ids): { checkedIds: Ids; partIds: Ids } {
  const checkedIds = new Set<string>();
  const partIds = new Set<string>();
  const visit = (node: TreeNode): 'all' | 'some' | 'none' => {
    let state: 'all' | 'some' | 'none';
    if (isGroup(node)) {
      const states = new Set((node.children ?? []).map(visit));
      const [only] = states;
      state = states.size === 1 && only ? only : 'some';
    } else {
      state = selectedIds.has(node.id) ? 'all' : 'none';
    }
    if (state === 'all') {
      checkedIds.add(node.id);
    }
    if (state === 'some') {
      partIds.add(node.id);
    }
    return state;
  };
  tree.roots.forEach(visit);
  return { checkedIds, partIds };
}

function enabledItems(tree: TreeIndex, node: TreeNode): string[] {
  if (isGroup(node)) {
    return (node.children ?? []).flatMap((child) => enabledItems(tree, child));
  }
  return tree.disabledIds.has(node.id) ? [] : [node.id];
}

/** The chosen items after the user changed the checked rows; a group stands for every enabled item under it. */
export function selectionAfter(
  tree: TreeIndex,
  selectedIds: Ids,
  checkedIds: Ids,
  next: Ids | 'all',
): Ids {
  const result = new Set(selectedIds);
  if (next === 'all') {
    for (const id of tree.roots.flatMap((node) => enabledItems(tree, node))) {
      result.add(id);
    }
    return result;
  }
  const changed = [
    ...[...next].filter((id) => !checkedIds.has(id)),
    ...[...checkedIds].filter((id) => !next.has(id)),
  ];
  for (const id of changed) {
    const node = tree.byId.get(id);
    const items = node ? enabledItems(tree, node) : [];
    // A group with a disabled, unchosen item never gets checked: choosing it again clears the rest.
    const isClearing = !next.has(id) || items.every((item) => selectedIds.has(item));
    for (const item of items) {
      if (isClearing) {
        result.delete(item);
      } else {
        result.add(item);
      }
    }
  }
  return result;
}
