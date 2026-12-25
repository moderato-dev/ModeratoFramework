import { useTranslation } from '@moderato-dev/i18n';
import { Alert, Stack, Text } from '@moderato-dev/ui-contracts/components';
import type { RefusedUserName } from '../lib/useSwitchUsers.js';

export function RefusedUsersAlert({ refused }: { refused: readonly RefusedUserName[] }) {
  const { t } = useTranslation('identity');
  if (refused.length === 0) {
    return null;
  }
  return (
    <Alert
      tone="warning"
      title={t('refused.title', { count: refused.length })}
      scrollIntoViewFor={refused.map((user) => user.appUserId).join()}
      testId="refused-users"
    >
      <Stack gap="xs">
        {refused.map((user) => (
          <Text key={user.appUserId}>
            {t('refused.user', { name: user.name, reason: user.detail })}
          </Text>
        ))}
      </Stack>
    </Alert>
  );
}
