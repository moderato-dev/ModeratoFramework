import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { FormProblem } from '@moderato-dev/shell';
import type { TableColumn } from '@moderato-dev/ui-contracts';
import {
  Badge,
  Button,
  EmptyState,
  Stack,
  Table,
  Text,
} from '@moderato-dev/ui-contracts/components';
import {
  identityQueries,
  removeRole,
  type GivenRoleItem,
} from '../../api/generated/identity/index.js';

interface GivenRolesTableProps {
  userId: string;
  roles: readonly GivenRoleItem[];
}

const idOf = (role: GivenRoleItem) => (role.unitId ? `${role.role}@${role.unitId}` : role.role);

export function GivenRolesTable({ userId, roles }: GivenRolesTableProps) {
  const { t } = useTranslation('identity');
  const remove = useApiMutation(
    ({ role, unitId }: GivenRoleItem, init) =>
      removeRole(userId, role, unitId ? { unitId } : undefined, init),
    { invalidates: [identityQueries.all()] },
  );
  const columns: TableColumn<GivenRoleItem>[] = [
    {
      id: 'role',
      header: t('roles.role'),
      isRowHeader: true,
      cell: (role) => (
        <Stack direction="row" gap="sm" align="center" wrap>
          <Text>{role.name}</Text>
          {role.isDefault ? <Badge>{t('roles.default')}</Badge> : null}
          {role.isDisabled ? <Badge tone="warning">{t('roles.disabled')}</Badge> : null}
        </Stack>
      ),
    },
    {
      id: 'level',
      header: t('roles.level'),
      cell: (role) => (role.unitId ? (role.unitName ?? role.unitId) : t('roles.everywhere')),
    },
    {
      id: 'source',
      header: t('roles.source'),
      cell: (role) => (role.isExternal ? t('roles.fromProvider') : t('roles.fromApp')),
    },
  ];
  if (roles.some((role) => role.canRemove)) {
    columns.push({
      id: 'action',
      header: t('column.action'),
      cell: (role) =>
        role.canRemove ? (
          <Button
            size="sm"
            testId={`remove-${idOf(role)}`}
            aria-label={t('roles.removeNamed', { name: role.name })}
            isDisabled={remove.isPending}
            onPress={() => {
              remove.mutate(role);
            }}
          >
            {t('roles.remove')}
          </Button>
        ) : null,
    });
  }
  return (
    <Stack gap="md">
      <FormProblem error={remove.error} testId="remove-role-problem" />
      <Table
        testId="user-roles"
        caption={t('user.tab.roles')}
        columns={columns}
        rows={roles}
        getRowId={idOf}
        emptyState={<EmptyState title={t('roles.empty')} />}
      />
    </Stack>
  );
}
