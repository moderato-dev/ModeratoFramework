import { useTranslation } from '@moderato-dev/i18n';
import { Button, Stack, Text } from '@moderato-dev/ui-contracts/components';
import type { SignInState } from '../flow.js';
import { hasPasskeySupport } from '../passkeys.js';
import { IdentifierForm } from './IdentifierForm.js';
import { SignInMethods } from './SignInMethods.js';

export interface IdentifierStepProps {
  state: SignInState;
  isPending: boolean;
  onIdentify: (userName: string) => void;
  onPasskey: () => void;
  /** Leaves the page: to a provider, or on as the user who is signed in already. */
  onLeave: (url: string) => void;
}

/** The first page: go on as the user the browser knows, with an own account, or through a provider. */
export function IdentifierStep({
  state,
  isPending,
  onIdentify,
  onPasskey,
  onLeave,
}: IdentifierStepProps) {
  const { t } = useTranslation('account');
  const { continueAs, hasLocalAccounts, methods } = state;
  return (
    <Stack gap="lg">
      {continueAs && (
        <Stack gap="md">
          <Button
            variant="primary"
            testId="continue-as"
            onPress={() => {
              onLeave(continueAs.url);
            }}
          >
            {t('continueAs', { name: continueAs.name })}
          </Button>
          <Text tone="muted">{t('otherAccount')}</Text>
        </Stack>
      )}
      {hasLocalAccounts && <IdentifierForm isPending={isPending} onSubmit={onIdentify} />}
      {state.hasPasskeys && hasPasskeySupport() && (
        <Button testId="sign-in-passkey" isDisabled={isPending} onPress={onPasskey}>
          {t('passkey.signIn')}
        </Button>
      )}
      {methods.length > 0 && <SignInMethods methods={methods} onChoose={onLeave} />}
    </Stack>
  );
}
