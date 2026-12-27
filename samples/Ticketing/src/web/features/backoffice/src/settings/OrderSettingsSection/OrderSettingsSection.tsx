import { useTranslation } from '@moderato-dev/i18n';
import { Card, Spinner } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import { getOrderSettingsQuery } from '@ticketing/api/reservations';
import { OrderSettingsForm } from './OrderSettingsForm.js';

export function OrderSettingsSection() {
  const { t } = useTranslation('backoffice');
  const { data } = useQuery(getOrderSettingsQuery());
  return (
    <Card title={t('settings.orders')} headingLevel={2}>
      {data ? <OrderSettingsForm settings={data} /> : <Spinner label={t('settings.loading')} />}
    </Card>
  );
}
