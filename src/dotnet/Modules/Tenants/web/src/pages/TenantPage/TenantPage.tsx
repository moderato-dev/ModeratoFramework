import { useTranslation } from '@moderato-dev/i18n';
import { Authorized, useRouteParams } from '@moderato-dev/shell';
import { Alert, PageHeader, Stack } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import { tenantsPermissions } from '../../lib/tenantsPermissions.js';
import { getTenant } from '../../queries.js';
import { tenantRoute } from '../../routes.js';
import { TenantUsersSection } from './TenantUsersSection.js';

export function TenantPage() {
  const { t } = useTranslation('tenants');
  const { tenantId } = useRouteParams(tenantRoute);
  const { data: tenant } = useQuery(getTenant(tenantId));
  if (!tenant) {
    return null;
  }
  return (
    <Stack gap="lg">
      <PageHeader title={tenant.name} description={tenant.slug} />
      {tenant.isSuspended ? (
        <Alert testId="tenant-suspended" tone="warning" title={t('suspended.title')}>
          {t('suspended.body')}
        </Alert>
      ) : null}
      <Authorized permission={tenantsPermissions.usersRead}>
        <TenantUsersSection key={tenantId} tenantId={tenantId} />
      </Authorized>
    </Stack>
  );
}
