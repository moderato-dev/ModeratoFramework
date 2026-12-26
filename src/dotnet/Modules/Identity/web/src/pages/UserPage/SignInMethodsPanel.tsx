import { useTranslation } from '@moderato-dev/i18n';
import type { TableColumn } from '@moderato-dev/ui-contracts';
import { Button, EmptyState, Stack, Table } from '@moderato-dev/ui-contracts/components';
import { useState } from 'react';
import type { UserAccessResponse, UserResponse } from '../../api/generated/identity/index.js';
import { RemoveLoginButton } from '../../components/RemoveLoginButton.js';
import { RemoveLoginDialog } from '../../components/RemoveLoginDialog.js';
import { MergeUsersDialog } from './MergeUsersDialog.js';
import { OneTimePasswordDialog } from './OneTimePasswordDialog.js';
import { ResetTwoFactorDialog } from './ResetTwoFactorDialog.js';

interface SignInMethodsPanelProps {
  user: UserResponse;
  access: UserAccessResponse;
}

interface SignInMethod {
  id: string;
  name: string;
  detail: string;
  /** Undefined: the password. */
  loginId?: string;
}

export function SignInMethodsPanel({ user, access }: SignInMethodsPanelProps) {
  const { t } = useTranslation('identity');
  const [dialog, setDialog] = useState<'password' | 'reset-two-factor' | 'merge'>();
  const [removed, setRemoved] = useState<{ loginId: string; name: string }>();
  const methods: SignInMethod[] = [
    ...(user.hasPassword
      ? [
          {
            id: 'password',
            name: t('methods.password'),
            detail: user.hasOneTimePassword ? t('methods.oneTime') : t('methods.own'),
          },
        ]
      : []),
    ...(user.hasTwoFactor
      ? [{ id: 'two-factor', name: t('methods.twoFactor'), detail: t('methods.twoFactorOn') }]
      : []),
    ...user.logins.map((login) => ({
      id: login.loginId,
      loginId: login.loginId,
      name: login.displayName ?? t('methods.provider'),
      detail: login.issuer ?? login.scheme,
    })),
  ];
  const columns: TableColumn<SignInMethod>[] = [
    { id: 'name', header: t('methods.name'), isRowHeader: true, cell: (method) => method.name },
    { id: 'detail', header: t('methods.detail'), cell: (method) => method.detail },
  ];
  // The last one stays: nobody could sign in as this user any more.
  if (access.canRemoveLogins && user.logins.length + (user.hasPassword ? 1 : 0) > 1) {
    columns.push({
      id: 'action',
      header: t('column.action'),
      cell: ({ loginId, name }) =>
        loginId === undefined ? null : (
          <RemoveLoginButton
            login={{ loginId, name }}
            onPress={() => {
              setRemoved({ loginId, name });
            }}
          />
        ),
    });
  }
  const canSetPassword = access.canSetOneTimePassword && !user.isExternal && !user.isOwnAccount;
  const canResetTwoFactor = access.canResetTwoFactor && user.hasTwoFactor && !user.isOwnAccount;
  const canMerge = access.canMerge && user.isEnabled && !user.isOwnAccount;
  const close = () => {
    setDialog(undefined);
    setRemoved(undefined);
  };
  return (
    <Stack gap="lg">
      <Table
        testId="sign-in-methods"
        caption={t('user.tab.sign-in-methods')}
        columns={columns}
        rows={methods}
        getRowId={(method) => method.id}
        emptyState={<EmptyState title={t('methods.empty')} />}
      />
      {canSetPassword || canResetTwoFactor || canMerge ? (
        <Stack direction="row" gap="sm" wrap>
          {canSetPassword ? (
            <Button
              testId="set-one-time-password"
              onPress={() => {
                setDialog('password');
              }}
            >
              {t('oneTime.open')}
            </Button>
          ) : null}
          {canResetTwoFactor ? (
            <Button
              testId="reset-two-factor"
              onPress={() => {
                setDialog('reset-two-factor');
              }}
            >
              {t('resetTwoFactor.open')}
            </Button>
          ) : null}
          {canMerge ? (
            <Button
              variant="secondary"
              testId="merge-users"
              onPress={() => {
                setDialog('merge');
              }}
            >
              {t('merge.open')}
            </Button>
          ) : null}
        </Stack>
      ) : null}
      {dialog === 'password' ? <OneTimePasswordDialog user={user} onClose={close} /> : null}
      {dialog === 'reset-two-factor' ? <ResetTwoFactorDialog user={user} onClose={close} /> : null}
      {dialog === 'merge' ? <MergeUsersDialog user={user} onClose={close} /> : null}
      {removed ? (
        <RemoveLoginDialog login={removed} userId={user.appUserId} onClose={close} />
      ) : null}
    </Stack>
  );
}
