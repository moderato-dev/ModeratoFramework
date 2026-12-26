import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { identityQueries, removeOwnPasskeyMutation } from '../../api/generated/identity/index.js';
import { PasswordForm } from '../../components/PasswordForm.js';
import { SignInChangeDialog } from '../../components/SignInChangeDialog.js';

interface RemovePasskeyDialogProps {
  passkeyId: string;
  name: string;
  onClose: () => void;
}

export function RemovePasskeyDialog({ passkeyId, name, onClose }: RemovePasskeyDialogProps) {
  const { t } = useTranslation('identity');
  const title = t('passkeys.removeOne', { name });
  const remove = useApiMutation(removeOwnPasskeyMutation(passkeyId), {
    invalidates: [identityQueries.all()],
  });
  return (
    <SignInChangeDialog title={title} onClose={onClose}>
      <PasswordForm
        title={title}
        text={t('passkeys.removeHelp')}
        submitLabel={t('passkeys.remove')}
        error={remove.error}
        isPending={remove.isPending}
        onSubmit={(currentPassword) => {
          remove.mutate({ currentPassword }, { onSuccess: onClose });
        }}
      />
    </SignInChangeDialog>
  );
}
