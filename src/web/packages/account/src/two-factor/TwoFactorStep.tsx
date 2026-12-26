import { useTranslation } from '@moderato-dev/i18n';
import { Button, Stack, Text } from '@moderato-dev/ui-contracts/components';
import { useState } from 'react';
import { hasPasskeySupport } from '../passkeys.js';
import type { SignInStepProps } from '../step.js';
import { CodeForm } from './CodeForm.js';
import type { SecondStepQuestion } from './questions.js';
import { WaysBack } from './WaysBack.js';

type Code = 'authenticator' | 'recovery-code' | 'reset-code';

/** After the password: the code of the authenticator app, a passkey, or a way back. */
export function TwoFactorStep({ state, isPending, onComplete, onPasskey }: SignInStepProps) {
  const { t } = useTranslation('account');
  const question = state.data as SecondStepQuestion;
  const [chosen, setChosen] = useState<Code>();
  const first = question.hasAuthenticator ? 'authenticator' : undefined;
  const asked = chosen ?? (question.codeSentBy ? 'reset-code' : first);
  const forms: Record<Code, { help: string; label: string }> = {
    authenticator: { help: t('twoFactor.body'), label: t('twoFactor.code') },
    'recovery-code': { help: t('recoveryCode.body'), label: t('recoveryCode.code') },
    'reset-code': {
      help: t(question.codeSentBy === 'phone' ? 'resetCode.phoneBody' : 'resetCode.mailBody'),
      label: t('resetCode.code'),
    },
  };
  return (
    <Stack gap="lg">
      {asked && (
        <CodeForm
          key={asked}
          title={t('twoFactor.title')}
          {...forms[asked]}
          isPending={isPending}
          onSubmit={(code) => {
            onComplete({ action: asked, code });
          }}
        />
      )}
      {question.hasPasskey &&
        (hasPasskeySupport() ? (
          <Button
            testId="use-passkey"
            variant={asked ? 'secondary' : 'primary'}
            isDisabled={isPending}
            onPress={() => {
              onPasskey('get');
            }}
          >
            {t('passkey.use')}
          </Button>
        ) : (
          <Text testId="no-passkey-support">{t('passkey.noSupport')}</Text>
        ))}
      <WaysBack
        question={question}
        isPending={isPending}
        onAuthenticator={
          first && asked !== first
            ? () => {
                setChosen(first);
              }
            : undefined
        }
        onRecoveryCode={
          asked === 'recovery-code'
            ? undefined
            : () => {
                setChosen('recovery-code');
              }
        }
        onSend={(way) => {
          setChosen(undefined);
          onComplete({ action: `send-${way}` });
        }}
      />
    </Stack>
  );
}
