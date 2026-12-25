import { useTranslation } from '@moderato-dev/i18n';
import { StatusBadge } from '@moderato-dev/ui-contracts/components';

export function UserStatusBadge({ isEnabled }: { isEnabled: boolean }) {
  const { t } = useTranslation('identity');
  return (
    <StatusBadge kind={isEnabled ? 'active' : 'inactive'} testId="user-status-badge">
      {isEnabled ? t('status.active') : t('status.blocked')}
    </StatusBadge>
  );
}
