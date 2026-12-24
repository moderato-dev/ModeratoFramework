import { useTranslation } from '@moderato-dev/i18n';
import { Badge } from '@moderato-dev/ui-contracts/components';

export function TenantStatusBadge({ isSuspended }: { isSuspended: boolean }) {
  const { t } = useTranslation('tenants');
  return (
    <Badge tone={isSuspended ? 'warning' : 'success'}>
      {isSuspended ? t('status.suspended') : t('status.active')}
    </Badge>
  );
}
