import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import type { TableColumn } from '@moderato-dev/ui-contracts';
import { Button, EmptyState, Table } from '@moderato-dev/ui-contracts/components';
import { useState } from 'react';
import {
  authorizationServerQueries,
  type PersonalKeyItem,
} from '../api/generated/authorization-server/index.js';
import { revokeKeyOf, useCanEnd, type Reach } from '../lib/reach.js';
import { ConfirmDialog } from './ConfirmDialog.js';
import { PersonalKeyDialog } from './PersonalKeyDialog.js';

interface PersonalKeysTableProps {
  reach: Reach;
  keys: readonly PersonalKeyItem[];
  isLoading: boolean;
}

export function PersonalKeysTable({ reach, keys, isLoading }: PersonalKeysTableProps) {
  const { t } = useTranslation('authorization-server');
  const canEnd = useCanEnd(reach);
  const [asked, setAsked] = useState<PersonalKeyItem | null>(null);
  const [copied, setCopied] = useState<PersonalKeyItem | null>(null);
  const revoke = useApiMutation(({ id }: { id: string }, init) => revokeKeyOf[reach](id, init), {
    invalidates: [authorizationServerQueries.all()],
  });
  const close = () => {
    revoke.reset();
    setAsked(null);
  };
  const columns: TableColumn<PersonalKeyItem>[] = [
    {
      id: 'key',
      header: t('column.key'),
      isRowHeader: true,
      cell: (key) => `${key.name} (${key.prefix}…)`,
    },
    {
      id: 'permissions',
      header: t('column.permissions'),
      cell: (key) => key.permissionGroups.join(', '),
    },
    {
      id: 'lastUsedAt',
      header: t('column.lastUsedAt'),
      cell: (key) => (key.lastUsedAt ? t('at', { at: new Date(key.lastUsedAt) }) : t('keys.never')),
    },
    {
      id: 'expiresAt',
      header: t('column.expiresAt'),
      cell: (key) => t('at', { at: new Date(key.expiresAt) }),
    },
  ];
  if (reach !== 'own') {
    columns.splice(1, 0, {
      id: 'user',
      header: t('column.user'),
      cell: (key) => key.userName ?? key.userId,
    });
  }
  if (keys.some((key) => key.unitNames.length > 0)) {
    columns.splice(
      columns.findIndex((column) => column.id === 'lastUsedAt'),
      0,
      {
        id: 'units',
        header: t('column.units'),
        cell: (key) => (key.unitNames.length > 0 ? key.unitNames.join(', ') : t('keys.allUnits')),
      },
    );
  }
  if (reach !== 'tenant' && keys.some((key) => key.tenantNames.length > 0)) {
    columns.push({
      id: 'tenant',
      header: t('column.tenant'),
      cell: (key) => key.tenantNames.join(', '),
    });
  }
  if (canEnd) {
    columns.push({
      id: 'action',
      header: t('column.action'),
      cell: (key) => (
        <>
          {reach === 'own' ? (
            <Button
              size="sm"
              variant="secondary"
              testId={`duplicate-${key.personalKeyId}`}
              aria-label={t('keys.duplicateNamed', { name: key.name })}
              onPress={() => {
                setCopied(key);
              }}
            >
              {t('keys.duplicate')}
            </Button>
          ) : null}
          <Button
            size="sm"
            variant="secondary"
            testId={`revoke-${key.personalKeyId}`}
            aria-label={t('keys.revokeNamed', { name: key.name })}
            onPress={() => {
              setAsked(key);
            }}
          >
            {t('keys.revoke')}
          </Button>
        </>
      ),
    });
  }
  return (
    <>
      <Table
        testId="personal-keys"
        caption={t('keys.title')}
        columns={columns}
        rows={keys}
        isLoading={isLoading}
        getRowId={(key) => key.personalKeyId}
        selectionMode="none"
        emptyState={<EmptyState title={t('keys.empty')} />}
      />
      {copied ? (
        <PersonalKeyDialog
          source={copied}
          onClose={() => {
            setCopied(null);
          }}
        />
      ) : null}
      {asked ? (
        <ConfirmDialog
          title={t('keys.revokeNamed', { name: asked.name })}
          consequence={t('keys.revokeConsequence')}
          confirm={t('keys.revoke')}
          error={revoke.error}
          isPending={revoke.isPending}
          onConfirm={() => {
            revoke.mutate({ id: asked.personalKeyId }, { onSuccess: close });
          }}
          onClose={close}
        />
      ) : null}
    </>
  );
}
