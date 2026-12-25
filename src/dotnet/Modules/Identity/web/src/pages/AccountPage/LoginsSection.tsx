import { useTranslation } from '@moderato-dev/i18n';
import { Card, DescriptionList, Text } from '@moderato-dev/ui-contracts/components';
import type { OwnLogin } from '../../api/generated/identity/index.js';

/** The accounts somewhere else this user signs in with. */
export function LoginsSection({ logins }: { logins: readonly OwnLogin[] }) {
  const { t } = useTranslation('identity');
  return (
    <Card title={t('account.logins')}>
      {logins.length === 0 ? (
        <Text tone="muted" testId="logins-empty">
          {t('account.noLogins')}
        </Text>
      ) : (
        <DescriptionList
          testId="logins"
          items={logins.map((login) => ({
            term: login.name ?? t('methods.provider'),
            description: login.issuer ?? login.scheme,
          }))}
        />
      )}
    </Card>
  );
}
