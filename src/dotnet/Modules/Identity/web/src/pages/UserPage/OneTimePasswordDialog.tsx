import { useApiMutation } from '@moderato-dev/api';
import { userLabel } from '../../lib/userLabel.js';
import { useTranslation } from '@moderato-dev/i18n';
import { FormProblem } from '@moderato-dev/shell';
import { Button, Dialog, Stack, Text } from '@moderato-dev/ui-contracts/components';
import {
  identityQueries,
  setOneTimePasswordMutation,
  type UserResponse,
} from '../../api/generated/identity/index.js';

interface OneTimePasswordDialogProps {
  user: UserResponse;
  onClose: () => void;
}

/** Asks first, then shows the password this once: closed, nobody can read it again. */
export function OneTimePasswordDialog({ user, onClose }: OneTimePasswordDialogProps) {
  const { t } = useTranslation('identity');
  const set = useApiMutation(setOneTimePasswordMutation(user.appUserId), {
    invalidates: [identityQueries.all()],
  });
  const password = set.data?.password;
  return (
    <Dialog
      isOpen
      testId="one-time-password-dialog"
      isDismissable={password === undefined}
      onOpenChange={(isOpen) => {
        if (!isOpen) {
          onClose();
        }
      }}
      title={t('oneTime.title', { name: userLabel(user) })}
      actions={
        password === undefined ? (
          <>
            <Button variant="secondary" testId="one-time-password-cancel" onPress={onClose}>
              {t('cancel')}
            </Button>
            <Button
              testId="one-time-password-confirm"
              isPending={set.isPending}
              onPress={() => {
                set.mutate({});
              }}
            >
              {t('oneTime.confirm')}
            </Button>
          </>
        ) : (
          <Button testId="one-time-password-close" onPress={onClose}>
            {t('close')}
          </Button>
        )
      }
    >
      <Stack gap="md">
        <FormProblem error={set.error} testId="one-time-password-problem" />
        <Text>{password === undefined ? t('oneTime.consequence') : t('oneTime.shown')}</Text>
        {password === undefined ? null : (
          <Text size="lg" weight="bold" testId="one-time-password">
            {password}
          </Text>
        )}
      </Stack>
    </Dialog>
  );
}
