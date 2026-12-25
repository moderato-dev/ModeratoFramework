import { useTranslation } from '@moderato-dev/i18n';
import { Button, Stack, Text } from '@moderato-dev/ui-contracts/components';
import { useEffect, useState } from 'react';
import { invalidLink, type AccountMail, type MailLink } from '../accountMail.js';
import { AccountLayout } from '../components/AccountLayout.js';
import { NewPasswordForm } from '../components/NewPasswordForm.js';
import { ProblemAlert } from '../components/ProblemAlert.js';
import type { PasswordRules } from '../passwordRules.js';
import { useSend } from '../useSend.js';

export interface ResetPasswordPageProps {
  appName: string;
  mail: AccountMail;
  link: MailLink;
  onSignIn: () => void;
  onForgot: () => void;
}

/** `/account/reset-password`: the link of the mail; a used or old link leads to a new mail. */
export function ResetPasswordPage(props: ResetPasswordPageProps) {
  const { appName, mail, link, onSignIn, onForgot } = props;
  const { t } = useTranslation('account');
  const { isDone, isPending, problem, send } = useSend();
  const [rules, setRules] = useState<PasswordRules>();
  useEffect(() => {
    // Only a help before typing: without them the server still says what is wrong.
    void mail.passwordRules().then((answer) => {
      setRules('value' in answer ? answer.value : undefined);
    });
  }, [mail]);

  if (isDone) {
    return (
      <AccountLayout appName={appName} title={t('resetPassword.doneTitle')}>
        <Text testId="password-reset">{t('resetPassword.doneBody')}</Text>
        <Button variant="primary" testId="back-to-sign-in" onPress={onSignIn}>
          {t('identifier.title')}
        </Button>
      </AccountLayout>
    );
  }
  if (!link.userId || !link.token || problem?.code === invalidLink) {
    return (
      <AccountLayout appName={appName} title={t('linkInvalid.title')}>
        <Text testId="link-invalid">{t('linkInvalid.resetBody')}</Text>
        <Button variant="primary" testId="forgot-password" onPress={onForgot}>
          {t('linkInvalid.newMail')}
        </Button>
      </AccountLayout>
    );
  }
  const refusal = problem?.reasons ? problem : undefined;
  return (
    <AccountLayout appName={appName} title={t('resetPassword.title')}>
      <Stack gap="lg">
        {!refusal && <ProblemAlert problem={problem} otherText={t('problem.other')} />}
        <NewPasswordForm
          title={t('resetPassword.title')}
          submitText={t('resetPassword.submit')}
          rules={rules}
          refusal={refusal}
          isPending={isPending}
          onSubmit={(password) => {
            send(mail.resetPassword(link, password));
          }}
        />
      </Stack>
    </AccountLayout>
  );
}
