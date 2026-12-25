import { useTranslation } from '@moderato-dev/i18n';
import type { TableColumn } from '@moderato-dev/ui-contracts';
import { Card, EmptyState, Table } from '@moderato-dev/ui-contracts/components';
import type {
  AuditRecordItem,
  AuditWireFieldChange,
  AuditWireValue,
} from '../../api/generated/audit/index.js';
import { useAuditText } from '../../lib/useAuditText.js';

const actions = ['created', 'changed', 'deleted', 'read', 'recorded'] as const;

interface Row extends AuditWireFieldChange {
  id: string;
}

export function AuditChangesSection({ record }: { record: AuditRecordItem }) {
  const { t } = useTranslation('audit');
  const text = useAuditText();

  const action = actions.find((value) => value === record.action) ?? 'recorded';
  const title = [text.record(record), t(`action.${action}`)].filter(Boolean).join(' · ');
  const rows = record.changes.map((change, index) => ({ ...change, id: String(index) }));

  const fieldName = ({ field, row }: Row): string => {
    const name = text.field(record.entityType, field);
    return row?.id ? t('row', { field: name, id: row.id }) : name;
  };
  const value = (change: Row, wire: AuditWireValue | null): string =>
    change.isValueExcluded ? t('field.excluded') : text.value(wire);
  const columns: TableColumn<Row>[] = [
    { id: 'field', header: t('field.name'), isRowHeader: true, cell: fieldName },
    { id: 'old', header: t('field.old'), cell: (change) => value(change, change.oldValue) },
    { id: 'new', header: t('field.new'), cell: (change) => value(change, change.newValue) },
  ];

  return (
    <Card title={title} headingLevel={3} testId="audit-changes">
      <Table
        caption={title}
        columns={columns}
        rows={rows}
        getRowId={(row) => row.id}
        emptyState={<EmptyState title={t('panel.noChanges')} />}
      />
    </Card>
  );
}
