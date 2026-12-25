import { useTranslation } from '@moderato-dev/i18n';
import { PageHeader, Stack } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import { getOwnAccount } from '../../queries.js';
import { AvatarSection } from './AvatarSection.js';
import { LoginsSection } from './LoginsSection.js';
import { PasswordSection } from './PasswordSection.js';
import { ProfileSection } from './ProfileSection.js';
import { SessionsSection } from './SessionsSection.js';

/** The own account of the signed-in user: profile, avatar, password, logins and sign-ins. */
export function AccountPage() {
  const { t } = useTranslation('identity');
  const { data: account } = useQuery(getOwnAccount());
  if (!account) {
    return null;
  }
  return (
    <Stack gap="lg">
      <PageHeader title={t('account.title')} description={t('account.description')} />
      <ProfileSection account={account} />
      {account.hasAvatars ? <AvatarSection account={account} /> : null}
      {account.password ? <PasswordSection rules={account.password} /> : null}
      <LoginsSection logins={account.logins} />
      <SessionsSection />
    </Stack>
  );
}
