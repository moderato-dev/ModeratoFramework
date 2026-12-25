import { useTranslation } from '@moderato-dev/i18n';
import { Button, Stack, Text } from '@moderato-dev/ui-contracts/components';
import type { UserListItem } from '../../api/generated/identity/index.js';
import type { SwitchUsersState } from '../../lib/useSwitchUsers.js';

interface SelectedUsersActionsProps {
  selected: readonly UserListItem[];
  change: SwitchUsersState;
}

export function SelectedUsersActions({ selected, change }: SelectedUsersActionsProps) {
  const { t } = useTranslation('identity');
  if (!change.canBlock && !change.canUnblock) {
    return null;
  }
  const active = selected.filter((user) => user.isEnabled);
  const blocked = selected.filter((user) => !user.isEnabled);
  return (
    <Stack direction="row" align="center" wrap>
      <Text testId="selected-count">{t('selected', { count: selected.length })}</Text>
      {change.canBlock ? (
        <Button
          size="sm"
          testId="block-selected"
          isDisabled={active.length === 0}
          isPending={change.isPending}
          onPress={() => {
            change.block(active);
          }}
        >
          {t('blockSelected', { count: active.length })}
        </Button>
      ) : null}
      {change.canUnblock ? (
        <Button
          size="sm"
          testId="unblock-selected"
          isDisabled={blocked.length === 0}
          isPending={change.isPending}
          onPress={() => {
            change.unblock(blocked);
          }}
        >
          {t('unblockSelected', { count: blocked.length })}
        </Button>
      ) : null}
    </Stack>
  );
}
