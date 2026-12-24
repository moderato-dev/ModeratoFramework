import { useTranslation } from '@moderato-dev/i18n';
import { useListSearch } from '@moderato-dev/shell';
import { Card, Pagination, Stack, Text, TextField } from '@moderato-dev/ui-contracts/components';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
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
        {data ? (
          <Text tone="muted" testId="user-count">
            {t('users.count', { count: data.totalItems })}
          </Text>
        ) : null}
        <TenantUsersTable
          tenantId={tenantId}
          users={data?.items ?? []}
          isLoading={list.isLoading(data)}
        />
        {pages ? <Pagination {...pages} /> : null}
      </Stack>
    </Card>
  );
}
