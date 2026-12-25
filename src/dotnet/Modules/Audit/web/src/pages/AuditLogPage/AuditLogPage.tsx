import { useTranslation } from '@moderato-dev/i18n';
import { useListSearch, useSidePanel } from '@moderato-dev/shell';
import { PageHeader, Pagination, Stack, Text } from '@moderato-dev/ui-contracts/components';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { findAuditRecords } from '../../queries.js';
import { auditLogRoute as route } from '../../routes.js';
import { AuditActionPanel } from './AuditActionPanel.js';
import { AuditFilterFields } from './AuditFilterFields.js';
import { AuditRecordsTable } from './AuditRecordsTable.js';

export function AuditLogPage() {
  const { t } = useTranslation('audit');
  const list = useListSearch(route);
  const action = useSidePanel('action');
  const { data } = useQuery({
    ...findAuditRecords(list.query),
    placeholderData: keepPreviousData,
  });

  const pages = list.pagination(data);

  return (
    <Stack gap="lg">
      <PageHeader title={t('title')} description={t('description')} />
      <AuditActionPanel
        action={action}
        main={
          <Stack gap="lg">
            {data ? (
              <Text tone="muted" testId="audit-count">
                {t('count', { count: data.totalItems })}
              </Text>
            ) : null}
            <AuditRecordsTable
              {...list.table}
              records={data?.items ?? []}
              isLoading={list.isLoading(data)}
              onOpen={action.open}
              filters={
                <AuditFilterFields
                  filters={list.filters}
                  onChange={(patch) => {
                    list.setFilters({ ...patch });
                  }}
                />
              }
            />
            {pages ? <Pagination {...pages} /> : null}
          </Stack>
        }
      />
    </Stack>
  );
}
