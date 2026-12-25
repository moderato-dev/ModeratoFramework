import { useTranslation } from '@moderato-dev/i18n';
import { Button, Stack, Text } from '@moderato-dev/ui-contracts/components';
import { AccountLayout } from '../components/AccountLayout.js';

export interface RefusedPageProps {
  appName: string;
  /** Signing in broke down on the way; nobody refused the user. */
  hasFailed?: boolean;
  onStartAgain: () => void;
}

/** `/sign-in-refused`: the app does not let the user in, or (`?reason=failed`) the sign-in broke down. */
export function RefusedPage({ appName, hasFailed = false, onStartAgain }: RefusedPageProps) {
  const { t } = useTranslation('account');
  return (
    <AccountLayout appName={appName} title={t(hasFailed ? 'refused.failedTitle' : 'refused.title')}>
      <Stack gap="lg">
        <Text testId={hasFailed ? 'sign-in-failed' : 'sign-in-refused'}>
          {t(hasFailed ? 'refused.failedBody' : 'refused.body')}
        </Text>
        <Button testId="start-again" onPress={onStartAgain}>
          {t(hasFailed ? 'refused.signInAgain' : 'startAgain')}
        </Button>
      </Stack>
    </AccountLayout>
  );
}
