import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import {
  identityQueries,
  replaceOwnRecoveryCodesMutation,
} from '../../api/generated/identity/index.js';
import { PasswordForm } from '../../components/PasswordForm.js';
import { RecoveryCodes } from '../../components/RecoveryCodes.js';
import { SignInChangeDialog } from '../../components/SignInChangeDialog.js';

export function NewRecoveryCodesDialog({ onClose }: { onClose: () => void }) {
  const { t } = useTranslation('identity');
  const replace = useApiMutation(replaceOwnRecoveryCodesMutation(), {
    invalidates: [identityQueries.all()],
  });
  const codes = replace.data?.recoveryCodes;
  return (
    <SignInChangeDialog title={t('recoveryCodes.new')} isDismissable={!codes} onClose={onClose}>
      {codes ? (
        <RecoveryCodes codes={codes} onClose={onClose} />
      ) : (
        <PasswordForm
          title={t('recoveryCodes.new')}
          text={t('recoveryCodes.newHelp')}
          submitLabel={t('recoveryCodes.new')}
          error={replace.error}
          isPending={replace.isPending}
          onSubmit={(currentPassword) => {
            replace.mutate({ currentPassword });
          }}
        />
      )}
    </SignInChangeDialog>
  );
}
