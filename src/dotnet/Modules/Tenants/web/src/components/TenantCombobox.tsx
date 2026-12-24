import { useTranslation } from '@moderato-dev/i18n';
import { Combobox } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import { useMatch, useNavigate } from '@tanstack/react-router';
import { useState } from 'react';
import { useDebounced } from '../lib/useDebounced.js';
import { getTenant, suggestTenants } from '../queries.js';
import { tenantRoute } from '../routes.js';

export function TenantCombobox() {
  const { t } = useTranslation('tenants');
  const navigate = useNavigate();
  const match = useMatch({ from: tenantRoute.id, shouldThrow: false });
  const tenantId = (match as { params: { tenantId: string } } | undefined)?.params.tenantId ?? null;
  const { data: current } = useQuery({
    ...getTenant(tenantId ?? ''),
    enabled: tenantId !== null,
    throwOnError: false,
  });
  // `null`: the user is not typing, the field shows the open tenant.
  const [typed, setTyped] = useState<string | null>(null);
  const name = (tenantId !== null && current?.name) || '';
  const wanted = typed === null || typed === name ? '' : typed;
  const search = useDebounced(wanted);
  const { data, isFetching } = useQuery({
    ...suggestTenants(search),
    throwOnError: false,
  });
  // Choices of an older search are never shown: a quick Enter would open the wrong organisation.
  const isSettled = search === wanted;
  return (
    <Combobox
      name="tenant-switcher"
      testId="tenant-switcher"
      label={t('switcher.label')}
      items={(isSettled ? (data?.items ?? []) : []).map((tenant) => ({
        id: tenant.tenantId,
        label: tenant.name,
        description: tenant.slug,
      }))}
      selectedId={tenantId}
      inputValue={typed ?? name}
      onInputChange={setTyped}
      onBlur={() => {
        setTyped(null);
      }}
      onSelectionChange={(id) => {
        if (id !== null && id !== tenantId) {
          setTyped(null);
          void navigate({ to: `/tenants/${id}` } as never);
        }
      }}
      isLoading={!isSettled || isFetching}
      emptyText={t('switcher.empty')}
    />
  );
}
