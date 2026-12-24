import { useTranslation } from '@moderato-dev/i18n';
import type { TableColumn, TableProps } from '@moderato-dev/ui-contracts';
import { EmptyState, Table } from '@moderato-dev/ui-contracts/components';
import type { AuditRecordItem } from '../../api/generated/audit/index.js';
import { useAuditText } from '../../lib/useAuditText.js';

interface AuditRecordsTableProps extends Pick<
  TableProps<AuditRecordItem>,
  'filters' | 'isLoading' | 'onClearFilters'
> {
  records: readonly AuditRecordItem[];
  /** Gets the action (scope) of the record. */
  onOpen: (scopeId: string) => void;
}

export function AuditRecordsTable({ records, onOpen, ...table }: AuditRecordsTableProps) {
  const { t } = useTranslation('audit');
  const text = useAuditText();

  const columns: TableColumn<AuditRecordItem>[] = [
    {
      id: 'when',
      header: t('column.when'),
      cell: (item) => t('at', { at: new Date(item.occurredAt) }),
    },
    {
      id: 'action',
      header: t('column.action'),
      isRowHeader: true,
      cell: (item) => text.action(item),
    },
    { id: 'record', header: t('column.record'), cell: (item) => text.record(item) },
    { id: 'user', header: t('column.user'), cell: (item) => item.userId ?? t('system') },
  ];

  return (
    <Table
      {...table}
      caption={t('title')}
      columns={columns}
      rows={records}
      getRowId={(item) => item.recordId}
      onRowAction={(recordId) => {
        const record = records.find((item) => item.recordId === recordId);
        if (record) {
          onOpen(record.scopeId);
        }
      }}
      emptyState={<EmptyState title={t('empty')} />}
      testId="audit-records"
    />
  );
}
