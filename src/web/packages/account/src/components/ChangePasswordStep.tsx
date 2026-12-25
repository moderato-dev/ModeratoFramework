import { useTranslation } from '@moderato-dev/i18n';
import { Text } from '@moderato-dev/ui-contracts/components';
import type { PasswordRules } from '../passwordRules.js';
import type { SignInStepProps } from '../step.js';
import { AccountField } from './AccountField.js';
import { NewPasswordForm } from './NewPasswordForm.js';

/** After a one-time password: the user chooses an own one before there is a session. */
export function ChangePasswordStep({ state, problem, isPending, onComplete }: SignInStepProps) {
  const { t } = useTranslation('account');
  return (
    <NewPasswordForm
      title={t('changePassword.title')}
      submitText={t('changePassword.submit')}
      rules={state.data as PasswordRules}
      refusal={problem?.code === 'bff.password-refused' ? problem : undefined}
      isPending={isPending}
      onSubmit={(newPassword) => {
        onComplete({ newPassword });
      }}
    >
      <Text>{t('changePassword.body')}</Text>
      <AccountField userName={state.userName ?? ''} />
    </NewPasswordForm>
  );
}
