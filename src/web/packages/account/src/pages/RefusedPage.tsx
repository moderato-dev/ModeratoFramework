import { useTranslation } from '@moderato-dev/i18n';
import { Button, Stack, Text } from '@moderato-dev/ui-contracts/components';
import { AccountLayout } from '../components/AccountLayout.js';

export interface RefusedPageProps {
  appName: string;
  onStartAgain: () => void;
}

/** `/sign-in-refused`: the provider knows the user, the app does not let them in. */
export function RefusedPage({ appName, onStartAgain }: RefusedPageProps) {
  const { t } = useTranslation('account');
  return (
    <AccountLayout appName={appName} title={t('refused.title')}>
      <Stack gap="lg">
        <Text testId="sign-in-refused">{t('refused.body')}</Text>
        <Button testId="start-again" onPress={onStartAgain}>
          {t('startAgain')}
        </Button>
      </Stack>
    </AccountLayout>
  );
}
