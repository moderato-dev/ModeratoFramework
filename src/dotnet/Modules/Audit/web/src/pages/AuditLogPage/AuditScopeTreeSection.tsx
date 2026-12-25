import { useTranslation } from '@moderato-dev/i18n';
import { Card, Stack, Text, Tree } from '@moderato-dev/ui-contracts/components';
import { useMemo } from 'react';
import type { AuditScopeTree } from '../../api/generated/audit/index.js';
import { scopeTreeOf } from '../../lib/scopeTreeOf.js';
import { useAuditText } from '../../lib/useAuditText.js';

interface AuditScopeTreeSectionProps {
  tree: AuditScopeTree;
  selectedId: string;
  onSelect: (scopeId: string) => void;
}

export function AuditScopeTreeSection({ tree, selectedId, onSelect }: AuditScopeTreeSectionProps) {
  const { t } = useTranslation('audit');
  const text = useAuditText();

  const scopeIds = useMemo(() => new Set(tree.records.map(({ scopeId }) => scopeId)), [tree]);
  const nodes = scopeTreeOf(tree.records, text.action);

  if (scopeIds.size < 2) {
    return null;
  }

  return (
    <Card title={t('panel.tree')} headingLevel={3}>
      <Stack>
        <Tree
          aria-label={t('panel.tree')}
          nodes={nodes}
          defaultExpandedIds={scopeIds}
          selectionMode="single"
          selectedIds={new Set([selectedId])}
          onSelectionChange={(ids) => {
            const [scopeId] = ids;
            if (scopeId !== undefined) {
              onSelect(scopeId);
            }
          }}
          testId="audit-tree"
        />
        {tree.isTruncated ? <Text tone="muted">{t('panel.truncated')}</Text> : null}
      </Stack>
    </Card>
  );
}
