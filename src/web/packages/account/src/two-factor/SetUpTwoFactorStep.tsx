import { useTranslation } from '@moderato-dev/i18n';
import { Button, Stack, Text } from '@moderato-dev/ui-contracts/components';
import { hasPasskeySupport } from '../passkeys.js';
import type { SignInStepProps } from '../step.js';
import { CodeForm } from './CodeForm.js';
import { AuthenticatorKey } from './AuthenticatorKey.js';
import type { SetUpQuestion } from './questions.js';
import { RecoveryCodes } from './RecoveryCodes.js';

/** After a reset: no way in before the user has a new second step. */
export function SetUpTwoFactorStep({ state, isPending, onComplete, onPasskey }: SignInStepProps) {
  const { t } = useTranslation('account');
  const { canAddPasskey, key, uri, isSetUp, recoveryCodes } = state.data as SetUpQuestion;
  if (isSetUp) {
    return (
      <Stack gap="lg">
        <Text>{t('setUp.done')}</Text>
        {recoveryCodes && recoveryCodes.length > 0 && <RecoveryCodes codes={recoveryCodes} />}
        <Button
          variant="primary"
          testId="set-up-continue"
          isPending={isPending}
          onPress={() => {
            onComplete({ action: 'continue' });
          }}
        >
          {t('setUp.continue')}
        </Button>
      </Stack>
    );
  }

  return (
    <Stack gap="lg">
      {key && uri ? (
        <>
          <AuthenticatorKey value={key} uri={uri} />
          <CodeForm
            title={t('setUp.title')}
            help={t('setUp.codeBody')}
            label={t('twoFactor.code')}
            isPending={isPending}
            onSubmit={(code) => {
              onComplete({ action: 'authenticator', code });
            }}
          />
        </>
      ) : (
        <>
          <Text>{t('setUp.body')}</Text>
          <Button
            variant="primary"
            testId="set-up-authenticator"
            isPending={isPending}
            onPress={() => {
              onComplete({ action: 'ask-authenticator' });
            }}
          >
            {t('setUp.authenticator')}
          </Button>
        </>
      )}
      {canAddPasskey && hasPasskeySupport() && (
        <Button
          testId="set-up-passkey"
          isDisabled={isPending}
          onPress={() => {
            onPasskey('create');
          }}
        >
          {t('setUp.passkey')}
        </Button>
      )}
    </Stack>
  );
}
