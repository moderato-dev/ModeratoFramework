import { useApiMutation } from '@moderato-dev/api';
import { userLabel } from '../../lib/userLabel.js';
import { useTranslation } from '@moderato-dev/i18n';
import { FormProblem } from '@moderato-dev/shell';
import { Button, Dialog, Stack, Text } from '@moderato-dev/ui-contracts/components';
import {
  identityQueries,
  resetTwoFactorMutation,
  type UserResponse,
} from '../../api/generated/identity/index.js';

interface ResetTwoFactorDialogProps {
  user: UserResponse;
  onClose: () => void;
}

/** For a user who lost the phone; the user gets a mail about it. */
export function ResetTwoFactorDialog({ user, onClose }: ResetTwoFactorDialogProps) {
  const { t } = useTranslation('identity');
  const reset = useApiMutation(resetTwoFactorMutation(user.appUserId), {
    invalidates: [identityQueries.all()],
    onSuccess: onClose,
  });
  return (
    <Dialog
      isOpen
      testId="reset-two-factor-dialog"
      onOpenChange={(isOpen) => {
        if (!isOpen) {
          onClose();
        }
      }}
      title={t('resetTwoFactor.title', { name: userLabel(user) })}
      actions={
        <>
          <Button variant="secondary" testId="reset-two-factor-cancel" onPress={onClose}>
            {t('cancel')}
          </Button>
          <Button
            testId="reset-two-factor-confirm"
            isPending={reset.isPending}
            onPress={() => {
              reset.mutate({});
            }}
          >
            {t('resetTwoFactor.confirm')}
          </Button>
        </>
      }
    >
      <Stack gap="md">
        <FormProblem error={reset.error} testId="reset-two-factor-problem" />
        <Text>{t('resetTwoFactor.consequence')}</Text>
      </Stack>
    </Dialog>
  );
}
