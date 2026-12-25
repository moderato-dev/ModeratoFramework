import { useTranslation } from '@moderato-dev/i18n';
import { Button, Stack, Text } from '@moderato-dev/ui-contracts/components';
import { AccountLayout } from '../components/AccountLayout.js';

export interface ConnectRefusedPageProps {
  appName: string;
  /** The OAuth error code of the address; anybody can put a text there, so only a code is shown. */
  error: string | null;
  onOpenApp: () => void;
}

const reasons: Partial<Record<string, 'notAllowed' | 'unavailable'>> = {
  unauthorized_client: 'notAllowed',
  access_denied: 'notAllowed',
  server_error: 'unavailable',
  temporarily_unavailable: 'unavailable',
};

/** `/account/connect-refused`: an application cannot connect, and the server could not tell the application itself. */
export function ConnectRefusedPage({ appName, error, onOpenApp }: ConnectRefusedPageProps) {
  const { t } = useTranslation('account');
  const reason = reasons[error ?? ''] ?? 'wrongRequest';
  return (
    <AccountLayout appName={appName} title={t(`connectRefused.${reason}.title`)}>
      <Stack gap="lg">
        <Text testId="connect-refused">{t(`connectRefused.${reason}.body`)}</Text>
        <Text>{t('connectRefused.close')}</Text>
        <Button testId="open-app" onPress={onOpenApp}>
          {t('connectRefused.openApp', { app: appName })}
        </Button>
        {error !== null && /^[a-z_]{1,40}$/.test(error) && (
          <Text tone="muted" size="sm" testId="connect-refused-code">
            {t('connectRefused.code', { code: error })}
          </Text>
        )}
      </Stack>
    </AccountLayout>
  );
}
