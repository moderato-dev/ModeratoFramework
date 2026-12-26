import { useTranslation } from '@moderato-dev/i18n';
import { useRuntimeConfig } from '@moderato-dev/shell';
import type { TableColumn } from '@moderato-dev/ui-contracts';
import {
  Alert,
  Button,
  Card,
  EmptyState,
  Stack,
  Table,
} from '@moderato-dev/ui-contracts/components';
import { useState } from 'react';
import type { OwnAccountResponse } from '../../api/generated/identity/index.js';
import { RemoveLoginButton } from '../../components/RemoveLoginButton.js';
import { RemoveLoginDialog } from '../../components/RemoveLoginDialog.js';
import { toneOf, type LoginResult } from '../../lib/loginResults.js';

interface LoginsSectionProps {
  account: OwnAccountResponse;
  /** The user comes back from adding a login. */
  result: LoginResult | undefined;
}

interface Login {
  loginId: string;
  name: string;
  detail: string;
}

/** The accounts somewhere else this user signs in with: add one, or remove one that is not the last. */
export function LoginsSection({ account, result }: LoginsSectionProps) {
  const { t } = useTranslation('identity');
  const { bffBaseUrl } = useRuntimeConfig();
  const [removed, setRemoved] = useState<Login>();
  const logins = account.logins.map((login) => ({
    loginId: login.loginId,
    name: login.name ?? t('methods.provider'),
    detail: login.issuer ?? login.scheme,
  }));
  const columns: TableColumn<Login>[] = [
    { id: 'name', header: t('methods.name'), isRowHeader: true, cell: (login) => login.name },
    { id: 'detail', header: t('methods.detail'), cell: (login) => login.detail },
  ];
  if (account.canChangeLogins && (logins.length > 1 || account.password)) {
    columns.push({
      id: 'action',
      header: t('column.action'),
      cell: (login) => (
        <RemoveLoginButton
          login={login}
          onPress={() => {
            setRemoved(login);
          }}
        />
      ),
    });
  }
  const add = () => {
    const returnUrl = encodeURIComponent(window.location.pathname);
    window.location.assign(`${bffBaseUrl}/bff/login/add?returnUrl=${returnUrl}`);
  };
  return (
    <Card
      title={t('account.logins')}
      actions={
        account.canChangeLogins ? (
          <Button variant="secondary" testId="add-login" onPress={add}>
            {t('login.add')}
          </Button>
        ) : null
      }
    >
      <Stack gap="md">
        {result ? (
          <Alert tone={toneOf(result)} testId="login-result">
            {t(`login.result.${result}`)}
          </Alert>
        ) : null}
        <Table
          testId="logins"
          caption={t('account.logins')}
          columns={columns}
          rows={logins}
          getRowId={(login) => login.loginId}
          emptyState={<EmptyState title={t('account.noLogins')} />}
        />
      </Stack>
      {removed ? (
        <RemoveLoginDialog
          login={removed}
          onClose={() => {
            setRemoved(undefined);
          }}
        />
      ) : null}
    </Card>
  );
}
