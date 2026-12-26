import { useTranslation } from '@moderato-dev/i18n';
import { Alert, TextField } from '@moderato-dev/ui-contracts/components';
import { useState } from 'react';
import { PasswordForm } from '../../components/PasswordForm.js';
import { RecoveryCodes } from '../../components/RecoveryCodes.js';
import { SignInChangeDialog } from '../../components/SignInChangeDialog.js';
import { useAddPasskey } from './useAddPasskey.js';

const maxNameLength = 100;

export function AddPasskeyDialog({ onClose }: { onClose: () => void }) {
  const { t } = useTranslation('identity');
  const [name, setName] = useState('');
  const { recoveryCodes, error, isPending, isStopped, add } = useAddPasskey(onClose);
  return (
    <SignInChangeDialog
      title={t('passkeys.add')}
      isDismissable={!recoveryCodes?.length}
      onClose={onClose}
    >
      {recoveryCodes?.length ? (
        <RecoveryCodes codes={recoveryCodes} onClose={onClose} />
      ) : (
        <PasswordForm
          title={t('passkeys.add')}
          text={t('passkeys.addHelp')}
          submitLabel={t('next')}
          error={error}
          isPending={isPending}
          onSubmit={(currentPassword) => {
            add(currentPassword, name);
          }}
        >
          {isStopped ? (
            <Alert tone="danger" testId="passkey-stopped">
              {t('passkeys.stopped')}
            </Alert>
          ) : null}
          <TextField
            name="name"
            testId="passkey-name"
            label={t('passkeys.nameField')}
            description={t('passkeys.nameHelp')}
            maxLength={maxNameLength}
            value={name}
            onChange={setName}
          />
        </PasswordForm>
      )}
    </SignInChangeDialog>
  );
}
