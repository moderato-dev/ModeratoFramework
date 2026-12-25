import { useTranslation } from '@moderato-dev/i18n';
import { useListSearch } from '@moderato-dev/shell';
import {
  PageHeader,
  Pagination,
  Select,
  Stack,
  Text,
  TextField,
} from '@moderato-dev/ui-contracts/components';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { TenantsTable } from '../../components/TenantsTable.js';
import { tenantStatuses } from '../../lib/tenantFilters.js';
import { findTenants } from '../../queries.js';
import { tenantsRoute as route } from '../../routes.js';

export function TenantsPage() {
  const { t } = useTranslation('tenants');
  const list = useListSearch(route);
  const { data } = useQuery({ ...findTenants(list.query), placeholderData: keepPreviousData });
  const pages = list.pagination(data);
  return (
    <Stack gap="lg">
      <PageHeader title={t('title')} description={t('description')} />
      <Stack direction="row" align="end" wrap>
        <TextField
          name="q"
          type="search"
          testId="tenant-search"
          label={t('search')}
          value={list.filters.q}
          onChange={(q) => {
            list.setFilters({ q });
          }}
        />
        <Select
          name="status"
          testId="tenant-status"
          label={t('status.label')}
          placeholder={t('status.all')}
          options={tenantStatuses.map((status) => ({
            value: status,
            label: t(`status.${status}`),
          }))}
          value={list.filters.status ?? null}
          onChange={(value) => {
            list.setFilters({ status: tenantStatuses.find((status) => status === value) });
          }}
        />
      </Stack>
      {data ? (
        <Text tone="muted" testId="tenant-count">
          {t('count', { count: data.totalItems })}
        </Text>
      ) : null}
      <TenantsTable tenants={data?.items ?? []} isLoading={list.isLoading(data)} />
      {pages ? <Pagination {...pages} /> : null}
    </Stack>
  );
}
