import { useTranslation } from '@moderato-dev/i18n';
import { Button } from '@moderato-dev/ui-contracts/components';
import type { SwitchableUser, SwitchUsersState } from '../lib/useSwitchUsers.js';
import { userLabel } from '../lib/userLabel.js';

interface SwitchUserButtonProps {
  user: SwitchableUser;
  change: SwitchUsersState;
}

export function SwitchUserButton({ user, change }: SwitchUserButtonProps) {
  const { t } = useTranslation('identity');
  const { isEnabled } = user;
  const name = userLabel(user);
  if (!(isEnabled ? change.canBlock : change.canUnblock)) {
    return null;
  }
  return (
    <Button
      size="sm"
      testId={`${isEnabled ? 'block' : 'unblock'}-${user.appUserId}`}
      aria-label={isEnabled ? t('blockNamed', { name }) : t('unblockNamed', { name })}
      isDisabled={change.isPending}
      onPress={() => {
        (isEnabled ? change.block : change.unblock)([user]);
      }}
    >
      {isEnabled ? t('block') : t('unblock')}
    </Button>
  );
}
