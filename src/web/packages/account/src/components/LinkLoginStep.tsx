import { useTranslation } from '@moderato-dev/i18n';
import { Alert, Button, Stack, Text } from '@moderato-dev/ui-contracts/components';
import type { LinkLoginQuestion } from '../linkLogin.js';
import type { SignInStepProps } from '../step.js';
import { LoginCodeForm } from './LoginCodeForm.js';

/** A new login with the address of a user of the app: the person proves that the account is theirs. */
export function LinkLoginStep({ state, isPending, onComplete, onLeave }: SignInStepProps) {
  const { t } = useTranslation('account');
  const { email, isCodeNeeded, oldSignInUrl, isOtherAccount } = state.data as LinkLoginQuestion;
  if (isCodeNeeded) {
    return <LoginCodeForm email={email} isPending={isPending} onAnswer={onComplete} />;
  }

  return (
    <Stack gap="lg">
      {isOtherAccount && (
        <Alert tone="danger" testId="other-account">
          {t('linkLogin.otherAccount', { email })}
        </Alert>
      )}
      <Text testId="old-sign-in-text">{t('linkLogin.oldSignIn', { email })}</Text>
      <Button
        variant="primary"
        testId="old-sign-in"
        isPending={isPending}
        onPress={() => {
          onLeave(oldSignInUrl ?? '');
        }}
      >
        {t('linkLogin.oldSignInButton')}
      </Button>
    </Stack>
  );
}
