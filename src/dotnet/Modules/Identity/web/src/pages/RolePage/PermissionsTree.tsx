import { useTranslation } from '@moderato-dev/i18n';
import type { TreeNode } from '@moderato-dev/ui-contracts';
import { Tree } from '@moderato-dev/ui-contracts/components';
import { useMemo } from 'react';
import type { PermissionItem } from '../../api/generated/identity/index.js';
import { permissionsOf, permissionTree } from '../../lib/permissionTree.js';

interface PermissionsTreeProps {
  permissions: readonly PermissionItem[];
  selected: readonly string[];
  isReadOnly: boolean;
  onChange: (permissions: string[]) => void;
}

const disabled = (nodes: readonly TreeNode[]): TreeNode[] =>
  nodes.map((node) => ({
    ...node,
    isDisabled: true,
    ...(node.children ? { children: disabled(node.children) } : {}),
  }));

/** The permissions by module and category, checked per item or per group; what the signed-in user does not hold cannot be changed. */
export function PermissionsTree({
  permissions,
  selected,
  isReadOnly,
  onChange,
}: PermissionsTreeProps) {
  const { t } = useTranslation('identity');
  const nodes = useMemo(() => {
    const tree = permissionTree(permissions);
    return isReadOnly ? disabled(tree) : tree;
  }, [permissions, isReadOnly]);
  const modules = useMemo(() => new Set(nodes.map((node) => node.id)), [nodes]);
  const selectedIds = useMemo(() => new Set(selected), [selected]);
  return (
    <Tree
      testId="role-permissions"
      aria-label={t('role.permissions')}
      nodes={nodes}
      defaultExpandedIds={modules}
      selectionMode="multiple"
      selectedIds={selectedIds}
      onSelectionChange={(ids) => {
        onChange(permissionsOf(ids));
      }}
    />
  );
}
