import { useTranslation } from '@moderato-dev/i18n';
import { Card, Spinner } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import { getPlatformOrderSettingsQuery } from '@ticketing/api/reservations';
import { PlatformOrderSettingsForm } from './PlatformOrderSettingsForm.js';

export function PlatformOrderSettingsSection() {
  const { t } = useTranslation('backoffice');
  const { data } = useQuery(getPlatformOrderSettingsQuery());
  return (
    <Card title={t('settings.orders')} headingLevel={2}>
      {data ? (
        <PlatformOrderSettingsForm settings={data} />
      ) : (
        <Spinner label={t('settings.loading')} />
      )}
    </Card>
  );
}
