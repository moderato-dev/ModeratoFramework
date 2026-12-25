import { useTranslation } from '@moderato-dev/i18n';
import { Link, PageHeader, Stack, TextField } from '@moderato-dev/ui-contracts/components';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { useDebounced } from '../lib/useDebounced.js';
import { useSeesTenantUsers } from '../lib/useSeesTenantUsers.js';
import { suggestTenants } from '../queries.js';
import { TenantsTable } from './TenantsTable.js';

export function TenantChooserSection() {
  const { t } = useTranslation('tenants');
  const seesUsers = useSeesTenantUsers();
  const [search, setSearch] = useState('');
  const { data } = useQuery({
    ...suggestTenants(useDebounced(search)),
    placeholderData: keepPreviousData,
  });
  return (
    <Stack gap="lg">
      <PageHeader
        title={t('chooser.title')}
        description={seesUsers ? t('chooser.description') : undefined}
      />
      <TextField
        name="tenant-search"
        type="search"
        testId="tenant-search"
        label={t('search')}
        value={search}
        onChange={setSearch}
      />
      <TenantsTable tenants={data?.items ?? []} isLoading={data === undefined} />
      <Link to="/tenants" testId="all-tenants">
        {t('chooser.all')}
      </Link>
    </Stack>
  );
}
