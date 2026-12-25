import { useTranslation } from '@moderato-dev/i18n';
import { Card, Spinner } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import { adminApi, type AdminReach } from '../../lib/reach.js';
import { McpClientsForm } from './McpClientsForm.js';

export function McpClientsSection({ reach = 'tenant' }: { reach?: AdminReach }) {
  const { t } = useTranslation('authorization-server');
  const { data } = useQuery(adminApi[reach].settings());
  return (
    <Card title={t('settings.title')} headingLevel={2}>
      {data ? (
        <McpClientsForm reach={reach} settings={data} />
      ) : (
        <Spinner label={t('settings.loading')} />
      )}
    </Card>
  );
}
