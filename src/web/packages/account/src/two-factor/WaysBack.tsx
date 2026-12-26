import { useTranslation } from '@moderato-dev/i18n';
import { Button, Stack, Text } from '@moderato-dev/ui-contracts/components';
import type { SecondStepQuestion } from './questions.js';

export interface WaysBackProps {
  question: SecondStepQuestion;
  isPending: boolean;
  /** Undefined: it is asked already, or the user has none. */
  onAuthenticator: (() => void) | undefined;
  onRecoveryCode: (() => void) | undefined;
  onSend: (way: 'mail' | 'phone') => void;
}

/** For a lost phone: what the app chose, and always whom to ask. */
export function WaysBack({
  question,
  isPending,
  onAuthenticator,
  onRecoveryCode,
  onSend,
}: WaysBackProps) {
  const { t } = useTranslation('account');
  return (
    <Stack gap="sm">
      <Text tone="muted">{t('waysBack.title')}</Text>
      {onAuthenticator && (
        <Button variant="ghost" testId="use-authenticator" onPress={onAuthenticator}>
          {t('waysBack.authenticator')}
        </Button>
      )}
      {question.hasRecoveryCodes && onRecoveryCode && (
        <Button variant="ghost" testId="use-recovery-code" onPress={onRecoveryCode}>
          {t('waysBack.recoveryCode')}
        </Button>
      )}
      {(['mail', 'phone'] as const).map(
        (way) =>
          question[way === 'mail' ? 'hasMailReset' : 'hasPhoneReset'] && (
            <Button
              key={way}
              variant="ghost"
              testId={`send-${way}`}
              isDisabled={isPending}
              onPress={() => {
                onSend(way);
              }}
            >
              {t(way === 'mail' ? 'waysBack.mail' : 'waysBack.phone')}
            </Button>
          ),
      )}
      <Text tone="muted">{t('waysBack.administrator')}</Text>
    </Stack>
  );
}
