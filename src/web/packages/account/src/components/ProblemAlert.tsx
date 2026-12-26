import { retryWait, tooManyRequestsText, useTranslation } from '@moderato-dev/i18n';
import { Alert } from '@moderato-dev/ui-contracts/components';
import { passkeyStopped, type SignInProblem } from '../flow.js';

const defaultRetryAfterSeconds = 60;

export interface ProblemAlertProps {
  problem: SignInProblem | undefined;
  /** For a problem without its own text; default: signing in does not work now. */
  otherText?: string;
}

/** Why it did not go on, in the user's language. */
export function ProblemAlert({ problem, otherText }: ProblemAlertProps) {
  const { t, language } = useTranslation('account');
  if (!problem) {
    return null;
  }

  const { unit, count } = retryWait(problem.retryAfterSeconds ?? defaultRetryAfterSeconds);
  const text = () => {
    switch (problem.code) {
      case 'bff.credentials-refused':
        return t('problem.credentials');
      case 'bff.sign-in-rate-limited':
        return unit === 'minutes'
          ? t('problem.tooManyAttemptsMinutes', { count })
          : t('problem.tooManyAttemptsSeconds', { count });
      case 'authorization-server.permission-group-required':
        return t('consent.groupRequired');
      case 'bff.passkey-refused':
        return t('problem.passkey');
      case passkeyStopped:
        return t('problem.passkeyStopped');
      case 'identity.second-step-refused':
        return t('problem.secondStep');
      case 'identity.reset-code-too-soon':
        return t('problem.codeTooSoon');
      case 'identity.login-code-wrong':
        return t('problem.codeWrong');
      case 'identity.login-code-limited':
        return unit === 'minutes'
          ? t('problem.tooManyCodesMinutes', { count })
          : t('problem.tooManyCodesSeconds', { count });
      case 'identity.merge-refused':
        return t('problem.mergeRefused');
      case 'bff.sign-in-step-mismatch':
        return t('problem.expired');
      default:
        return problem.isRateLimited
          ? tooManyRequestsText(language, problem.retryAfterSeconds)
          : (otherText ?? t('problem.unknown'));
    }
  };
  return (
    <Alert tone="danger" testId="sign-in-problem">
      {text()}
    </Alert>
  );
}
