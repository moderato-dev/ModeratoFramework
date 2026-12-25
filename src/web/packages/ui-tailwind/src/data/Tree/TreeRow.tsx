import type { TreeNode } from '@moderato-dev/ui-contracts';
import { createContext, use } from 'react';
import {
  Button,
  CheckboxButton,
  CheckboxField,
  type TreeItemContentRenderProps,
} from 'react-aria-components';
import styles from '../data.module.css';

/** Ids of the groups of which only some items are chosen. A context: React Aria keeps rendered rows. */
export const PartIdsContext = createContext<ReadonlySet<string>>(new Set());

export function TreeRow({
  node,
  row,
  testId,
}: {
  node: TreeNode;
  row: TreeItemContentRenderProps;
  testId: string | undefined;
}) {
  const isPart = use(PartIdsContext).has(node.id);
  return (
    <div className={styles['tree__content']}>
      {row.hasChildItems ? (
        <Button slot="chevron" className={styles['tree__toggle']} data-testid={testId}>
          <span aria-hidden="true">{row.isExpanded ? '▾' : '▸'}</span>
        </Button>
      ) : (
        <span className={styles['tree__toggle']} />
      )}
      {row.selectionMode === 'multiple' ? (
        <CheckboxField
          slot="selection"
          isIndeterminate={isPart}
          className={styles['tree__check'] ?? ''}
        >
          <CheckboxButton className={styles['table__checkbox']}>
            <span aria-hidden="true">{isPart ? '–' : row.isSelected ? '✓' : ''}</span>
          </CheckboxButton>
        </CheckboxField>
      ) : null}
      <span className={styles['tree__label']}>{node.label}</span>
      {node.detail === undefined ? null : (
        <span className={styles['tree__detail']}>{node.detail}</span>
      )}
    </div>
  );
}
