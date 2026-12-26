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

const shownAtField = ['bff.password-refused', 'authorization-server.tenant-not-found'];
// Nothing to start again: no one is known yet, or an application waits for an answer.
const notSigningIn = ['identifier', 'choose-tenant', 'consent'];

/** `/account`: shows the step the server is at. */
export function SignInPage({ appName, flow, goTo, steps = {} }: SignInPageProps) {
  const { t } = useTranslation('account');
  const signIn = useSignIn(flow, goTo);
  const { state, problem, isPending, send } = signIn;
  const titles: Partial<Record<string, string>> = {
    password: t('password.title'),
    'change-password': t('changePassword.title'),
    'choose-tenant': t('chooseTenant.title'),
    consent: t('consent.title'),
    'two-factor': t('twoFactor.title'),
    'set-up-two-factor': t('setUp.title'),
    'link-login': t('linkLogin.title'),
    'merge-users': t('mergeUsers.title'),
  };
  const isSigningIn = state !== undefined && !notSigningIn.includes(state.step);
  const isShownAtField = problem !== undefined && shownAtField.includes(problem.code);
  return (
    <AccountLayout appName={appName} title={titles[state?.step ?? ''] ?? t('identifier.title')}>
      <Stack gap="lg">
        {!isShownAtField && <ProblemAlert problem={problem} />}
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
        {isSigningIn && (
          <Button
            variant="ghost"
            testId="start-again"
            onPress={() => {
              send((server) => server.restart());
            }}
          >
            {t(state.step === 'merge-users' ? 'mergeUsers.no' : 'startAgain')}
          </Button>
        )}
      </Stack>
    </AccountLayout>
  );
}
