import { useTranslation } from '@moderato-dev/i18n';
import { Alert, DescriptionList, Stack, Text } from '@moderato-dev/ui-contracts/components';
import type { UserPermissionsResponse } from '../../api/generated/identity/index.js';

interface ExternalRolesAlertProps {
  roles: Pick<UserPermissionsResponse, 'lastSignInAt' | 'rolesSyncedAt'>;
}

export function ExternalRolesAlert({ roles }: ExternalRolesAlertProps) {
  const { t } = useTranslation('identity');
  const at = (time: string | null | undefined) =>
    time ? t('at', { at: new Date(time) }) : t('lastSignIn.Never');
  return (
    <Alert tone="info" live="off" title={t('external.title')} testId="external-roles">
      <Stack gap="sm">
        <Text>{t('external.body')}</Text>
        <DescriptionList
          items={[
            { term: t('column.lastSignIn'), description: at(roles.lastSignInAt) },
            { term: t('external.syncedAt'), description: at(roles.rolesSyncedAt) },
          ]}
        />
      </Stack>
    </Alert>
  );
}
