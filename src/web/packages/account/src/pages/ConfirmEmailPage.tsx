import { useTranslation } from '@moderato-dev/i18n';
import { Button, Stack, Text } from '@moderato-dev/ui-contracts/components';
import { invalidLink, type AccountMail, type MailLink } from '../accountMail.js';
import { AccountLayout } from '../components/AccountLayout.js';
import { ProblemAlert } from '../components/ProblemAlert.js';
import { useSend } from '../useSend.js';

export interface ConfirmEmailPageProps {
  appName: string;
  mail: AccountMail;
  link: MailLink;
  onOpenApp: () => void;
}

/** `/account/confirm-email`: the user confirms with a button, because mail scanners open every link. */
export function ConfirmEmailPage({ appName, mail, link, onOpenApp }: ConfirmEmailPageProps) {
  const { t } = useTranslation('account');
  const { isDone, isPending, problem, send } = useSend();
  const isInvalid = !link.userId || !link.token || !link.newEmail || problem?.code === invalidLink;
  if (isDone || isInvalid) {
    return (
      <AccountLayout
        appName={appName}
        title={isDone ? t('confirmEmail.doneTitle') : t('linkInvalid.title')}
      >
        <Text testId={isDone ? 'email-confirmed' : 'link-invalid'}>
          {isDone
            ? t('confirmEmail.doneBody', { email: link.newEmail })
            : t('linkInvalid.confirmBody')}
        </Text>
        <Button testId="open-app" onPress={onOpenApp}>
          {t('connectRefused.openApp', { app: appName })}
        </Button>
      </AccountLayout>
    );
  }
  return (
    <AccountLayout appName={appName} title={t('confirmEmail.title')}>
      <Stack gap="lg">
        <ProblemAlert problem={problem} otherText={t('problem.other')} />
        <Text testId="new-email">{t('confirmEmail.body', { email: link.newEmail })}</Text>
        <Button
          variant="primary"
          testId="confirm-email"
          isPending={isPending}
          onPress={() => {
            send(mail.confirmEmail(link));
          }}
        >
          {t('confirmEmail.submit')}
        </Button>
      </Stack>
    </AccountLayout>
  );
}
