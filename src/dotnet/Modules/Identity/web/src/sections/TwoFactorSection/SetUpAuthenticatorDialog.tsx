import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import {
  identityQueries,
  setOwnAuthenticatorMutation,
  startOwnAuthenticatorMutation,
} from '../../api/generated/identity/index.js';
import { PasswordForm } from '../../components/PasswordForm.js';
import { RecoveryCodes } from '../../components/RecoveryCodes.js';
import { SignInChangeDialog } from '../../components/SignInChangeDialog.js';
import { AuthenticatorCodeForm } from './AuthenticatorCodeForm.js';

/** The password, then the key with the first code, then the recovery codes. */
export function SetUpAuthenticatorDialog({ onClose }: { onClose: () => void }) {
  const { t } = useTranslation('identity');
  const start = useApiMutation(startOwnAuthenticatorMutation());
  const set = useApiMutation(setOwnAuthenticatorMutation(), {
    invalidates: [identityQueries.all()],
  });
  const codes = set.data?.recoveryCodes;
  const authenticator = start.data;
  return (
    <SignInChangeDialog
      title={t('authenticator.setUp')}
      isDismissable={!codes?.length}
      onClose={onClose}
    >
      {!authenticator ? (
        <PasswordForm
          title={t('authenticator.setUp')}
          text={t('authenticator.help')}
          submitLabel={t('next')}
          error={start.error}
          isPending={start.isPending}
          onSubmit={(currentPassword) => {
            start.mutate({ currentPassword });
          }}
        />
      ) : codes?.length ? (
        <RecoveryCodes codes={codes} onClose={onClose} />
      ) : (
        <AuthenticatorCodeForm
          authenticator={authenticator}
          error={set.error}
          isPending={set.isPending}
          onSubmit={(code) => {
            set.mutate(
              { setUpToken: authenticator.setUpToken, code },
              {
                onSuccess: ({ recoveryCodes }) => {
                  if (recoveryCodes.length === 0) {
                    onClose();
                  }
                },
              },
            );
          }}
        />
      )}
    </SignInChangeDialog>
  );
}
