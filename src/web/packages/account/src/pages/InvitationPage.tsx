import { useTranslation } from '@moderato-dev/i18n';
import { Button, Stack, Text } from '@moderato-dev/ui-contracts/components';
import { useEffect, useState } from 'react';
import { AccountLayout } from '../components/AccountLayout.js';
import { InvitationAccountForm } from '../components/InvitationAccountForm.js';
import { ProblemAlert } from '../components/ProblemAlert.js';
import { invalidInvitation, type InvitationLink, type OpenedInvitation } from '../invitation.js';
import type { Answer } from '../request.js';

export interface InvitationPageProps {
  appName: string;
  invitation: InvitationLink;
  /** The sign-in ended here: it could not accept the invitation. */
  isRefused: boolean;
  goTo: (url: string) => void;
  onSignIn: () => void;
}

/** `/account/accept-invitation`: accepts with a button or a new password, because mail scanners open every link. */
export function InvitationPage(props: InvitationPageProps) {
  const { appName, invitation, isRefused, goTo, onSignIn } = props;
  const { t } = useTranslation('account');
  const [answer, setAnswer] = useState<Answer<OpenedInvitation>>();
  const [isUsed, setIsUsed] = useState(false);
  useEffect(() => {
    if (!isRefused) {
      void invitation.open().then(setAnswer);
    }
  }, [invitation, isRefused]);

  const problem = answer && 'problem' in answer ? answer.problem : undefined;
  if (isRefused || isUsed || problem?.code === invalidInvitation) {
    return (
      <AccountLayout
        appName={appName}
        title={t(isRefused ? 'invitation.refusedTitle' : 'invitation.invalidTitle')}
      >
        <Text testId={isRefused ? 'invitation-refused' : 'invitation-invalid'}>
          {t(isRefused ? 'invitation.refusedBody' : 'invitation.invalidBody')}
        </Text>
        <Button testId="back-to-sign-in" onPress={onSignIn}>
          {t('invitation.haveAccount')}
        </Button>
      </AccountLayout>
    );
  }
  const opened = answer && 'value' in answer ? answer.value : undefined;
  const { signInPath } = opened ?? {};
  return (
    <AccountLayout appName={appName} title={t('invitation.title')}>
      <Stack gap="lg">
        <ProblemAlert problem={problem} otherText={t('problem.other')} />
        {!answer && <Text>{t('loading')}</Text>}
        {opened && (
          <Text testId="invitation">
            {t('invitation.body', {
              organisation: opened.tenantName ?? appName,
              email: opened.email,
            })}
          </Text>
        )}
        {signInPath && (
          <>
            <Text>{t('invitation.signInHelp')}</Text>
            <Button
              variant="primary"
              testId="accept-invitation"
              onPress={() => {
                goTo(signInPath);
              }}
            >
              {t('invitation.signIn')}
            </Button>
          </>
        )}
        {opened && !signInPath && (
          <InvitationAccountForm
            opened={opened}
            invitation={invitation}
            goTo={goTo}
            onInvalid={() => {
              setIsUsed(true);
            }}
          />
        )}
      </Stack>
    </AccountLayout>
  );
}
