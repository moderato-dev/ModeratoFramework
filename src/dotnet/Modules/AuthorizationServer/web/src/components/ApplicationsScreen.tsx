import { useTranslation } from '@moderato-dev/i18n';
import { usePermission, type useListSearch } from '@moderato-dev/shell';
import { Card, PageHeader, Pagination, Select, Stack } from '@moderato-dev/ui-contracts/components';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { adminApi, type AdminReach } from '../lib/reach.js';
import type { applicationsRoute } from '../routes.js';
import { McpClientsSection } from '../settings/McpClientsSection/McpClientsSection.js';
import { AdminPersonalKeysCard } from './AdminPersonalKeysCard.js';
import { ApplicationsTable } from './ApplicationsTable.js';
import { ConnectionsTable } from './ConnectionsTable.js';

interface ApplicationsScreenProps {
  reach: AdminReach;
  list: ReturnType<typeof useListSearch<typeof applicationsRoute>>;
}

/** Everything about applications in one place: per product, per user, the personal keys and who may connect. */
export function ApplicationsScreen({ reach, list }: ApplicationsScreenProps) {
  const { t } = useTranslation('authorization-server');
  const api = adminApi[reach];
  const canChangeSettings = usePermission(api.settingsPermission);
  const { page, pageSize, clientId } = list.query;
  const { data: applications } = useQuery(api.applications({ Page: 1, PageSize: 100 }));
  const { data } = useQuery({
    ...api.connections({ Page: page, PageSize: pageSize, ...(clientId ? { clientId } : {}) }),
    placeholderData: keepPreviousData,
  });
  const pages = list.pagination(data);
  return (
    <Stack gap="lg">
      <PageHeader
        title={reach === 'platform' ? t('platform.title') : t('title')}
        description={t('description')}
      />
      <Card title={t('applications.title')} headingLevel={2}>
        <ApplicationsTable reach={reach} />
      </Card>
      <Card title={t('connections.title')} headingLevel={2}>
        <Stack gap="md">
          <ConnectionsTable
            {...list.table}
            reach={reach}
            connections={data?.items ?? []}
            isLoading={list.isLoading(data)}
            filters={
              <Select
                name="clientId"
                label={t('connections.filter')}
                placeholder={t('connections.all')}
                options={(applications?.items ?? []).map((item) => ({
                  value: item.clientId,
                  label: item.displayName ?? item.clientId,
                }))}
                value={list.filters.clientId ?? null}
                onChange={(value) => {
                  list.setFilters({ clientId: value ?? undefined });
                }}
                testId="connections-application"
              />
            }
          />
          {pages ? <Pagination {...pages} /> : null}
        </Stack>
      </Card>
      <AdminPersonalKeysCard reach={reach} />
      {canChangeSettings ? <McpClientsSection reach={reach} /> : null}
    </Stack>
  );
}
