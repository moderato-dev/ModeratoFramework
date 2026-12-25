import type { TreeNode } from '@moderato-dev/ui-contracts';
import type { PermissionItem } from '../api/generated/identity/index.js';

const groupPrefix = 'group:';

/** `set-default` -> `Set default`. */
const wordsOf = (segment: string) => {
  const words = segment.replaceAll('-', ' ');
  return words.charAt(0).toUpperCase() + words.slice(1);
};

interface Group {
  id: string;
  label: string;
  items: TreeNode[];
  groups: Map<string, Group>;
}

const newGroup = (id: string, label: string): Group => ({
  id,
  label,
  items: [],
  groups: new Map(),
});

const toNode = (group: Group): TreeNode => {
  const children = [...group.items, ...[...group.groups.values()].map(toNode)];
  return {
    id: group.id,
    label: group.label,
    children,
    isDisabled: children.every((child) => child.isDisabled === true),
  };
};

/**
 * The permissions as a tree by module and category: `identity.users.read` is the item `Read` under `Users` under `Identity`.
 * A permission the signed-in user does not hold is disabled: it cannot be put in a role, nor taken out of it.
 */
export function permissionTree(permissions: readonly PermissionItem[]): TreeNode[] {
  const modules = new Map<string, Group>();
  for (const { permission, isHeld } of permissions) {
    const [module = permission, ...rest] = permission.split('.');
    const item: TreeNode = {
      id: permission,
      label: wordsOf(rest.at(-1) ?? module),
      isDisabled: !isHeld,
    };
    let group = modules.get(module) ?? newGroup(`${groupPrefix}${module}`, wordsOf(module));
    modules.set(module, group);
    for (const category of rest.slice(0, -1)) {
      const id = `${group.id}.${category}`;
      const next = group.groups.get(category) ?? newGroup(id, wordsOf(category));
      group.groups.set(category, next);
      group = next;
    }
    group.items.push(item);
  }
  return [...modules.values()].map(toNode);
}

/** The permissions of a selection: groups are no permissions. */
export const permissionsOf = (selectedIds: ReadonlySet<string>) =>
  [...selectedIds].filter((id) => !id.startsWith(groupPrefix)).toSorted();
