import { useTranslation } from '@moderato-dev/i18n';
import { StatusBadge } from '@moderato-dev/ui-contracts/components';

export function TenantStatusBadge({ isSuspended }: { isSuspended: boolean }) {
  const { t } = useTranslation('tenants');
  return (
    <StatusBadge kind={isSuspended ? 'attention' : 'active'}>
      {isSuspended ? t('status.suspended') : t('status.active')}
    </StatusBadge>
  );
}
