import { useTranslation } from '@moderato-dev/i18n';
import { Button, Stack, Text } from '@moderato-dev/ui-contracts/components';
import { AccountLayout } from '../components/AccountLayout.js';

export interface RefusedPageProps {
  appName: string;
  /** The `reason` of the address: `failed` (it broke down on the way, nobody refused the user), or `email-known`. */
  reason?: string | null;
  onStartAgain: () => void;
}

const bodies: Partial<Record<string, 'emailKnownBody' | 'failedBody'>> = {
  failed: 'failedBody',
  'email-known': 'emailKnownBody',
};

/** `/sign-in-refused`: the app does not let the user in, or the sign-in broke down. */
export function RefusedPage({ appName, reason, onStartAgain }: RefusedPageProps) {
  const { t } = useTranslation('account');
  const hasFailed = reason === 'failed';
  return (
    <AccountLayout appName={appName} title={t(hasFailed ? 'refused.failedTitle' : 'refused.title')}>
      <Stack gap="lg">
        <Text testId={hasFailed ? 'sign-in-failed' : 'sign-in-refused'}>
          {t(`refused.${bodies[reason ?? ''] ?? 'body'}`)}
        </Text>
        <Button testId="start-again" onPress={onStartAgain}>
          {t(hasFailed ? 'refused.signInAgain' : 'startAgain')}
        </Button>
      </Stack>
    </AccountLayout>
  );
}
