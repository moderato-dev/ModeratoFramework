import { useTranslation } from '@moderato-dev/i18n';
import { Button, Form, Stack, Text, TextField } from '@moderato-dev/ui-contracts/components';
import { useState } from 'react';
import type { AccountMail } from '../accountMail.js';
import { AccountLayout } from '../components/AccountLayout.js';
import { ProblemAlert } from '../components/ProblemAlert.js';
import { useSend } from '../useSend.js';

export interface ForgotPasswordPageProps {
  appName: string;
  mail: AccountMail;
  onSignIn: () => void;
}

const isEmail = (text: string) => /^[^@\s]+@[^@\s]+$/.test(text);

/** `/account/forgot-password`: mails a link; the answer is the same for an address without an account. */
export function ForgotPasswordPage({ appName, mail, onSignIn }: ForgotPasswordPageProps) {
  const { t } = useTranslation('account');
  const { isDone, isPending, problem, send } = useSend();
  const [email, setEmail] = useState('');
  const [isWrong, setIsWrong] = useState(false);
  const title = isDone ? t('forgotPassword.sentTitle') : t('forgotPassword.title');
  return (
    <AccountLayout appName={appName} title={title}>
      <Stack gap="lg">
        <ProblemAlert problem={problem} otherText={t('problem.other')} />
        {isDone ? (
          <Text testId="reset-mail-sent">
            {t('forgotPassword.sentBody', { email: email.trim() })}
          </Text>
        ) : (
          <Form
            aria-label={title}
            onSubmit={() => {
              const address = email.trim();
              setIsWrong(!isEmail(address));
              if (isEmail(address)) {
                send(mail.forgotPassword(address));
              }
            }}
          >
            <Text>{t('forgotPassword.body')}</Text>
            <TextField
              name="email"
              testId="email"
              type="email"
              label={t('forgotPassword.email')}
              autoComplete="email"
              isRequired
              value={email}
              onChange={setEmail}
              error={isWrong ? t('forgotPassword.emailWrong') : undefined}
            />
            <Button type="submit" variant="primary" testId="send-reset-mail" isPending={isPending}>
              {t('forgotPassword.submit')}
            </Button>
          </Form>
        )}
        <Button variant="ghost" testId="back-to-sign-in" onPress={onSignIn}>
          {t('backToSignIn')}
        </Button>
      </Stack>
    </AccountLayout>
  );
}
