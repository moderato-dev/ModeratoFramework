import { useTranslation } from '@moderato-dev/i18n';
import type { TableColumn } from '@moderato-dev/ui-contracts';
import { Button, EmptyState, Stack, Table } from '@moderato-dev/ui-contracts/components';
import { useState } from 'react';
import type { UserAccessResponse, UserResponse } from '../../api/generated/identity/index.js';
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
}

export function SignInMethodsPanel({ user, access }: SignInMethodsPanelProps) {
  const { t } = useTranslation('identity');
  const [isSetting, setIsSetting] = useState(false);
  const [isResetting, setIsResetting] = useState(false);
  const canSetPassword = access.canSetOneTimePassword && !user.isExternal && !user.isOwnAccount;
  const canReset = access.canResetTwoFactor && user.hasTwoFactor && !user.isOwnAccount;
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
      id: `${login.scheme} ${login.issuer ?? ''}`,
      name: login.displayName ?? t('methods.provider'),
      detail: login.issuer ?? login.scheme,
    })),
  ];
  const columns: TableColumn<SignInMethod>[] = [
    { id: 'name', header: t('methods.name'), isRowHeader: true, cell: (method) => method.name },
    { id: 'detail', header: t('methods.detail'), cell: (method) => method.detail },
  ];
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
      <Stack direction="row" gap="sm" wrap>
        {canSetPassword ? (
          <Button
            testId="set-one-time-password"
            onPress={() => {
              setIsSetting(true);
            }}
          >
            {t('oneTime.open')}
          </Button>
        ) : null}
        {canReset ? (
          <Button
            testId="reset-two-factor"
            onPress={() => {
              setIsResetting(true);
            }}
          >
            {t('resetTwoFactor.open')}
          </Button>
        ) : null}
      </Stack>
      {isSetting ? (
        <OneTimePasswordDialog
          user={user}
          onClose={() => {
            setIsSetting(false);
          }}
        />
      ) : null}
      {isResetting ? (
        <ResetTwoFactorDialog
          user={user}
          onClose={() => {
            setIsResetting(false);
          }}
        />
      ) : null}
    </Stack>
  );
}
