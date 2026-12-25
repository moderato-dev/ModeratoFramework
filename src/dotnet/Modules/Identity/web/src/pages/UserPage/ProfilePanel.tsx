import { useTranslation } from '@moderato-dev/i18n';
import { Alert, DescriptionList, Stack } from '@moderato-dev/ui-contracts/components';
import type { UserResponse } from '../../api/generated/identity/index.js';
import { ProfileForm } from './ProfileForm.js';

interface ProfilePanelProps {
  user: UserResponse;
  canEdit: boolean;
}

export function ProfilePanel({ user, canEdit }: ProfilePanelProps) {
  const { t } = useTranslation('identity');
  const isForm = canEdit && !user.isExternal;
  const facts = [
    ...(isForm ? [] : [{ term: t('profile.name'), description: user.displayName }]),
    ...(user.userName ? [{ term: t('profile.userName'), description: user.userName }] : []),
    ...(user.email ? [{ term: t('profile.email'), description: user.email }] : []),
    {
      term: t('column.lastSignIn'),
      description: user.lastSignInAt
        ? t('at', { at: new Date(user.lastSignInAt) })
        : t('lastSignIn.Never'),
    },
  ];
  return (
    <Stack gap="lg">
      {user.isExternal ? (
        <Alert tone="info" live="off" testId="external-profile">
          {t('profile.external')}
        </Alert>
      ) : null}
      <DescriptionList testId="profile" items={facts} />
      {isForm ? <ProfileForm user={user} /> : null}
    </Stack>
  );
}
