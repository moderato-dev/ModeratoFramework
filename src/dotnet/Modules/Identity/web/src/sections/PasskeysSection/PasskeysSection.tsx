import { useTranslation } from '@moderato-dev/i18n';
import type { TableColumn } from '@moderato-dev/ui-contracts';
import {
  Button,
  Card,
  EmptyState,
  Stack,
  Table,
  Text,
} from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import type { OwnPasskey } from '../../api/generated/identity/index.js';
import { listOwnPasskeys } from '../../queries.js';
import { AddPasskeyDialog } from './AddPasskeyDialog.js';
import { RemovePasskeyDialog } from './RemovePasskeyDialog.js';

/** The passkeys of the signed-in user; nothing for a user without a password of this app. */
export function PasskeysSection() {
  const { t } = useTranslation('identity');
  const { data } = useQuery(listOwnPasskeys());
  const [isAdding, setIsAdding] = useState(false);
  const [removing, setRemoving] = useState<OwnPasskey>();
  if (!data?.isAvailable) {
    return null;
  }

  const nameOf = (passkey: OwnPasskey) => passkey.name ?? t('passkeys.unnamed');
  const columns: TableColumn<OwnPasskey>[] = [
    { id: 'name', header: t('passkeys.name'), isRowHeader: true, cell: nameOf },
    {
      id: 'addedAt',
      header: t('passkeys.addedAt'),
      cell: ({ addedAt }) => t('at', { at: new Date(addedAt) }),
    },
    {
      id: 'remove',
      header: t('passkeys.actions'),
      cell: (passkey) => (
        <Button
          variant="ghost"
          testId={`passkey-remove-${passkey.passkeyId}`}
          aria-label={t('passkeys.removeOne', { name: nameOf(passkey) })}
          onPress={() => {
            setRemoving(passkey);
          }}
        >
          {t('passkeys.remove')}
        </Button>
      ),
    },
  ];
  return (
    <Card
      title={t('passkeys.title')}
      actions={
        <Button
          testId="passkey-add"
          onPress={() => {
            setIsAdding(true);
          }}
        >
          {t('passkeys.add')}
        </Button>
      }
    >
      <Stack gap="md">
        <Text>{t(data.isSecondStep ? 'passkeys.secondStep' : 'passkeys.signIn')}</Text>
        <Table
          testId="passkeys"
          caption={t('passkeys.title')}
          columns={columns}
          rows={data.passkeys}
          getRowId={(passkey) => passkey.passkeyId}
          emptyState={<EmptyState title={t('passkeys.empty')} />}
        />
      </Stack>
      {isAdding ? (
        <AddPasskeyDialog
          onClose={() => {
            setIsAdding(false);
          }}
        />
      ) : null}
      {removing ? (
        <RemovePasskeyDialog
          passkeyId={removing.passkeyId}
          name={nameOf(removing)}
          onClose={() => {
            setRemoving(undefined);
          }}
        />
      ) : null}
    </Card>
  );
}
