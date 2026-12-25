import { useTranslation } from '@moderato-dev/i18n';
import type { TableColumn } from '@moderato-dev/ui-contracts';
import { Badge, EmptyState, Link, Stack, Table, Text } from '@moderato-dev/ui-contracts/components';
import { useState } from 'react';
import type { RoleResponse } from '../../api/generated/identity/index.js';
import { CopyRoleDialog } from '../RolePage/CopyRoleDialog.js';
import { DefaultRoleDialog } from './DefaultRoleDialog.js';
import { RoleActions } from './RoleActions.js';

export function RolesTable({
  roles,
  hasOwnRoles,
}: {
  roles: readonly RoleResponse[];
  hasOwnRoles: boolean;
}) {
  const { t } = useTranslation('identity');
  const [dialog, setDialog] = useState<{ kind: 'copy' | 'default'; role: RoleResponse } | null>(
    null,
  );
  const close = () => {
    setDialog(null);
  };
  const columns: TableColumn<RoleResponse>[] = [
    {
      id: 'name',
      header: t('role.name'),
      isRowHeader: true,
      cell: (role) => (
        <Stack direction="row" gap="sm" align="center" wrap>
          <Link to={`/roles/${encodeURIComponent(role.role)}`}>{role.name}</Link>
          {role.isStatic ? <Badge>{t('roles.fixed')}</Badge> : null}
          {role.isDefault ? <Badge>{t('roles.default')}</Badge> : null}
          {role.isDisabled ? <Badge tone="warning">{t('roles.disabled')}</Badge> : null}
        </Stack>
      ),
    },
    {
      id: 'description',
      header: t('role.description'),
      cell: (role) => <Text tone="muted">{role.description ?? ''}</Text>,
    },
    { id: 'users', header: t('roles.users'), cell: (role) => String(role.users) },
    {
      id: 'action',
      header: t('column.action'),
      cell: (role) => (
        <RoleActions
          role={role}
          hasOwnRoles={hasOwnRoles}
          onDialog={(kind) => {
            setDialog({ kind, role });
          }}
        />
      ),
    },
  ];
  return (
    <>
      <Table
        testId="roles"
        caption={t('roles.title')}
        columns={columns}
        rows={roles}
        getRowId={(role) => role.role}
        emptyState={<EmptyState title={t('roles.none')} />}
      />
      {dialog?.kind === 'copy' ? <CopyRoleDialog role={dialog.role} onClose={close} /> : null}
      {dialog?.kind === 'default' ? <DefaultRoleDialog role={dialog.role} onClose={close} /> : null}
    </>
  );
}
