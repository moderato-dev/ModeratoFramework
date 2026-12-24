import type { TreeNode } from '@moderato-dev/ui-contracts';
import type { AuditRecordItem } from '../api/generated/audit/index.js';

/** One node per action, under the action it followed from; under the root when that one is not visible. */
export function scopeTreeOf(
  records: readonly AuditRecordItem[],
  label: (record: AuditRecordItem) => string,
): TreeNode[] {
  const scopes = new Map<string, AuditRecordItem>();
  for (const record of records) {
    if (!scopes.has(record.scopeId)) {
      scopes.set(record.scopeId, record);
    }
  }
  const nodesUnder = (parentId: string | undefined): TreeNode[] =>
    [...scopes.values()]
      .filter(({ parentScopeId }) =>
        parentId === undefined
          ? !parentScopeId || !scopes.has(parentScopeId)
          : parentScopeId === parentId,
      )
      .map((record) => ({
        id: record.scopeId,
        label: label(record),
        children: nodesUnder(record.scopeId),
      }));
  return nodesUnder(undefined);
}
