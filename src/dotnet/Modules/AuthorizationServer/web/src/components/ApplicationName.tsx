import { useTranslation } from '@moderato-dev/i18n';
import { Badge, Stack, Text } from '@moderato-dev/ui-contracts/components';

interface ApplicationNameProps {
  application: { clientId: string; displayName: string | null; isVerified: boolean };
}

/** The name of an application. One that nobody checked can lie about its name: then its client ID is shown too. */
export function ApplicationName({ application }: ApplicationNameProps) {
  const { t } = useTranslation('authorization-server');
  const { clientId, displayName, isVerified } = application;
  if (isVerified) {
    return <>{displayName ?? clientId}</>;
  }
  return (
    <Stack gap="xs">
      <Stack direction="row" gap="sm" align="center" wrap>
        <Text>{displayName ?? clientId}</Text>
        <Badge tone="warning">{t('notVerified')}</Badge>
      </Stack>
      <Text tone="muted" size="sm">
        {clientId}
      </Text>
    </Stack>
  );
}
