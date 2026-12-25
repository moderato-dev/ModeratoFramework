import { useTranslation } from '@moderato-dev/i18n';
import { Card, Spinner } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import { getOwnTenantProfileQuery } from '../../api/generated/tenants/index.js';
import { OrganisationForm } from './OrganisationForm.js';

export function OrganisationSection() {
  const { t } = useTranslation('tenants');
  const { data } = useQuery(getOwnTenantProfileQuery());
  return (
    <Card title={t('settings.title')} headingLevel={2}>
      {data ? <OrganisationForm profile={data} /> : <Spinner label={t('settings.loading')} />}
    </Card>
  );
}
