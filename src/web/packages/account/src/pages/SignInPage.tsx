import { useTranslation } from '@moderato-dev/i18n';
import { Button, Spinner, Stack } from '@moderato-dev/ui-contracts/components';
import { AccountLayout } from '../components/AccountLayout.js';
import { ProblemAlert } from '../components/ProblemAlert.js';
import { StepScreen } from '../components/StepScreen.js';
import type { SignInFlow } from '../flow.js';
import type { SignInStep } from '../step.js';
import { useSignIn } from '../useSignIn.js';

export interface SignInPageProps {
  appName: string;
  flow: SignInFlow;
  goTo: (url: string) => void;
  steps?: Readonly<Record<string, SignInStep>> | undefined;
}

/** `/account`: shows the step the server is at. */
export function SignInPage({ appName, flow, goTo, steps = {} }: SignInPageProps) {
  const { t } = useTranslation('account');
  const signIn = useSignIn(flow, goTo);
  const { state, problem, isPending, send } = signIn;
  const titles: Partial<Record<string, string>> = {
    password: t('password.title'),
    'change-password': t('changePassword.title'),
  };
  const isFirst = !state || state.step === 'identifier';
  return (
    <AccountLayout appName={appName} title={titles[state?.step ?? ''] ?? t('identifier.title')}>
      <Stack gap="lg">
        {problem?.code !== 'bff.password-refused' && <ProblemAlert problem={problem} />}
        {!state && isPending && <Spinner label={t('loading')} />}
        {!state && !isPending && (
          <Button
            testId="retry"
            onPress={() => {
              send((server) => server.show());
            }}
          >
            {t('retry')}
          </Button>
        )}
        {state && <StepScreen {...signIn} state={state} steps={steps} onLeave={goTo} />}
        {!isFirst && (
          <Button
            variant="ghost"
            testId="start-again"
            onPress={() => {
              send((server) => server.restart());
            }}
          >
            {t('startAgain')}
          </Button>
        )}
      </Stack>
    </AccountLayout>
  );
}
