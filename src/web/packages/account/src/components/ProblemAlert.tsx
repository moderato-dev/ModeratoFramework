import { useTranslation } from '@moderato-dev/i18n';
import { Alert } from '@moderato-dev/ui-contracts/components';
import type { SignInProblem } from '../flow.js';

export interface ProblemAlertProps {
  problem: SignInProblem | undefined;
}

/** Why the sign-in did not go on, in the user's language. */
export function ProblemAlert({ problem }: ProblemAlertProps) {
  const { t } = useTranslation('account');
  if (!problem) {
    return null;
  }

  const seconds = problem.retryAfterSeconds ?? 60;
  const text = () => {
    switch (problem.code) {
      case 'bff.credentials-refused':
        return t('problem.credentials');
      case 'bff.sign-in-rate-limited':
        return seconds > 90
          ? t('problem.tooManyAttemptsMinutes', { count: Math.ceil(seconds / 60) })
          : t('problem.tooManyAttemptsSeconds', { count: seconds });
      case 'authorization-server.permission-group-required':
        return t('consent.groupRequired');
      case 'bff.sign-in-step-mismatch':
        return t('problem.expired');
      default:
        return t('problem.unknown');
    }
  };
  return (
    <Alert tone="danger" testId="sign-in-problem">
      {text()}
    </Alert>
  );
}
