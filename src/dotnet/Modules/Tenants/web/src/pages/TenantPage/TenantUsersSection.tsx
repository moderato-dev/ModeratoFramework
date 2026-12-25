import { useTranslation } from '@moderato-dev/i18n';
import { useListSearch } from '@moderato-dev/shell';
import {
  Card,
  Pagination,
  Select,
  Stack,
  Text,
  TextField,
} from '@moderato-dev/ui-contracts/components';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { userStatuses } from '../../lib/tenantFilters.js';
import { findTenantUsers } from '../../queries.js';
import { tenantRoute } from '../../routes.js';
import { TenantUsersTable } from './TenantUsersTable.js';

export function TenantUsersSection({ tenantId }: { tenantId: string }) {
  const { t } = useTranslation('tenants');
  const list = useListSearch(tenantRoute);
  const { data } = useQuery({
    ...findTenantUsers(tenantId, list.query),
    placeholderData: keepPreviousData,
  });
  const pages = list.pagination(data);
  return (
    <Card title={t('users.title')}>
      <Stack gap="lg">
        {data ? (
          <Text tone="muted" testId="user-count">
            {t('users.count', { count: data.totalItems })}
          </Text>
        ) : null}
        <TenantUsersTable
          tenantId={tenantId}
          {...list.table}
          users={data?.items ?? []}
          isLoading={list.isLoading(data)}
          filters={
            <>
              <TextField
                name="q"
                type="search"
                testId="user-search"
                label={t('users.search')}
                value={list.filters.q}
                onChange={(q) => {
                  list.setFilters({ q });
                }}
              />
              <Select
                name="status"
                testId="user-status"
                label={t('status.label')}
                placeholder={t('status.all')}
                options={userStatuses.map((status) => ({
                  value: status,
                  label: t(`users.${status}`),
                }))}
                value={list.filters.status ?? null}
                onChange={(value) => {
                  list.setFilters({ status: userStatuses.find((status) => status === value) });
                }}
              />
            </>
          }
        />
        {pages ? <Pagination {...pages} /> : null}
      </Stack>
    </Card>
  );
}
