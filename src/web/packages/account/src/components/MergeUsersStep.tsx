import { useTranslation } from '@moderato-dev/i18n';
import { Button, Stack, Text } from '@moderato-dev/ui-contracts/components';
import type { SignInStepProps } from '../step.js';

/** The added login is already of another user of the app: one of the two, after the person confirms. */
export function MergeUsersStep({ state, isPending, onComplete }: SignInStepProps) {
  const { t } = useTranslation('account');
  const { name } = state.data as { name: string };
  return (
    <Stack gap="lg">
      <Text testId="merge-users-text">{t('mergeUsers.body', { name })}</Text>
      <Text>{t('mergeUsers.forGood')}</Text>
      <Button
        variant="primary"
        testId="merge-users"
        isPending={isPending}
        onPress={() => {
          onComplete({});
        }}
      >
        {t('mergeUsers.submit')}
      </Button>
    </Stack>
  );
}
