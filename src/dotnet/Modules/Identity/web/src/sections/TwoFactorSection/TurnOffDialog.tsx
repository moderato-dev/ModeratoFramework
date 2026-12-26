import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import {
  identityQueries,
  turnOffOwnTwoFactorMutation,
} from '../../api/generated/identity/index.js';
import { PasswordForm } from '../../components/PasswordForm.js';
import { SignInChangeDialog } from '../../components/SignInChangeDialog.js';

export function TurnOffDialog({ onClose }: { onClose: () => void }) {
  const { t } = useTranslation('identity');
  const turnOff = useApiMutation(turnOffOwnTwoFactorMutation(), {
    invalidates: [identityQueries.all()],
  });
  return (
    <SignInChangeDialog title={t('twoFactor.turnOff')} onClose={onClose}>
      <PasswordForm
        title={t('twoFactor.turnOff')}
        text={t('twoFactor.turnOffHelp')}
        submitLabel={t('twoFactor.turnOff')}
        error={turnOff.error}
        isPending={turnOff.isPending}
        onSubmit={(currentPassword) => {
          turnOff.mutate({ currentPassword }, { onSuccess: onClose });
        }}
      />
    </SignInChangeDialog>
  );
}
