import { useTranslation } from '@moderato-dev/i18n';
import type { TableColumn } from '@moderato-dev/ui-contracts';
import { EmptyState, Link, Table } from '@moderato-dev/ui-contracts/components';
import type { TenantListItem } from '../api/generated/tenants/index.js';
import { TenantStatusBadge } from './TenantStatusBadge.js';

export function TenantsTable({
  tenants,
  isLoading,
}: {
  tenants: readonly TenantListItem[];
  isLoading: boolean;
}) {
  const { t } = useTranslation('tenants');
  const columns: TableColumn<TenantListItem>[] = [
    {
      id: 'name',
      header: t('column.name'),
      isRowHeader: true,
      cell: (tenant) => (
        <Link to={`/tenants/${tenant.tenantId}`} testId={`tenant-${tenant.slug}`}>
          {tenant.name}
        </Link>
      ),
    },
    { id: 'slug', header: t('column.slug'), cell: (tenant) => tenant.slug },
    {
      id: 'status',
      header: t('column.status'),
      cell: (tenant) => <TenantStatusBadge isSuspended={tenant.isSuspended} />,
    },
  ];
  return (
    <Table
      testId="tenants"
      caption={t('title')}
      columns={columns}
      rows={tenants}
      getRowId={(tenant) => tenant.tenantId}
      isLoading={isLoading}
      emptyState={<EmptyState title={t('empty')} />}
    />
  );
}
