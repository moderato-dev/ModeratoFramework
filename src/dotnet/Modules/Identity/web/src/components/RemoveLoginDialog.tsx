import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { FormProblem } from '@moderato-dev/shell';
import { Button, Dialog, Stack, Text } from '@moderato-dev/ui-contracts/components';
import {
  identityQueries,
  removeOwnLogin,
  removeUserLogin,
} from '../api/generated/identity/index.js';

interface RemoveLoginDialogProps {
  login: { loginId: string; name: string };
  /** Undefined: a login of the signed-in user. */
  userId?: string;
  onClose: () => void;
}

/** Asks first: after this the account somewhere else opens nothing here any more. */
export function RemoveLoginDialog({ login, userId, onClose }: RemoveLoginDialogProps) {
  const { t } = useTranslation('identity');
  const remove = useApiMutation(
    (_: Record<string, never>, init) =>
      userId === undefined
        ? removeOwnLogin(login.loginId, init)
        : removeUserLogin(userId, login.loginId, init),
    { invalidates: [identityQueries.all()], onSuccess: onClose },
  );
  return (
    <Dialog
      isOpen
      testId="remove-login-dialog"
      title={t('login.removeTitle', { name: login.name })}
      onOpenChange={(isOpen) => {
        if (!isOpen) {
          onClose();
        }
      }}
      actions={
        <>
          <Button variant="secondary" testId="remove-login-cancel" onPress={onClose}>
            {t('cancel')}
          </Button>
          <Button
            variant="danger"
            testId="remove-login-confirm"
            isPending={remove.isPending}
            onPress={() => {
              remove.mutate({});
            }}
          >
            {t('login.remove')}
          </Button>
        </>
      }
    >
      <Stack gap="md">
        <FormProblem error={remove.error} testId="remove-login-problem" />
        <Text>{t(userId === undefined ? 'login.removeOwn' : 'login.removeOfUser')}</Text>
      </Stack>
    </Dialog>
  );
}
