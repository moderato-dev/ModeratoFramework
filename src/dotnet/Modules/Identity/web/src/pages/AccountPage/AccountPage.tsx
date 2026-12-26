import { useTranslation } from '@moderato-dev/i18n';
import { AccountSections, lazyPage, type AccountSection } from '@moderato-dev/shell';
import { PageHeader, Stack } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import type { LoginResult } from '../../lib/loginResults.js';
import { getOwnAccount } from '../../queries.js';
import { EmailSection } from './EmailSection.js';
import { LoginsSection } from './LoginsSection.js';
import { PasswordSection } from './PasswordSection.js';
import { ProfileSection } from './ProfileSection.js';
import { SessionsSection } from './SessionsSection.js';
import { SignInHistorySection } from './SignInHistorySection.js';

// In its own file: the upload code is only for apps with avatars.
const avatarSections: readonly AccountSection[] = [
  { id: 'avatar', component: lazyPage(() => import('./AvatarSection.js'), 'AvatarSection') },
];

interface AccountPageProps {
  sections: readonly AccountSection[];
  loginResult: LoginResult | undefined;
}

/** The own account of the signed-in user: profile, avatar, password, logins, sign-ins and what other modules add. */
export function AccountPage({ sections, loginResult }: AccountPageProps) {
  const { t } = useTranslation('identity');
  const { data: account } = useQuery(getOwnAccount());
  if (!account) {
    return null;
  }
  return (
    <Stack gap="lg">
      <PageHeader title={t('account.title')} description={t('account.description')} />
      <ProfileSection account={account} />
      {account.hasAvatars ? <AccountSections sections={avatarSections} /> : null}
      {account.canChangeEmail ? <EmailSection /> : null}
      {account.password ? <PasswordSection rules={account.password} /> : null}
      <LoginsSection account={account} result={loginResult} />
      <SessionsSection />
      <SignInHistorySection />
      <AccountSections sections={sections} />
    </Stack>
  );
}
