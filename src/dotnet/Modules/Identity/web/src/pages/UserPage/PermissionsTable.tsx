import { useTranslation } from '@moderato-dev/i18n';
import type { TableColumn } from '@moderato-dev/ui-contracts';
import { EmptyState, Stack, Table, Text } from '@moderato-dev/ui-contracts/components';
import type {
  PermissionSourceItem,
  UserPermissionItem,
} from '../../api/generated/identity/index.js';

export function PermissionsTable({ permissions }: { permissions: readonly UserPermissionItem[] }) {
  const { t } = useTranslation('identity');
  const describe = ({ roleName: role, unitId, unitName, isExternal }: PermissionSourceItem) => {
    const level = unitId ? (unitName ?? unitId) : t('roles.everywhere');
    return isExternal
      ? t('permissions.fromProvider', { role, level })
      : t('permissions.from', { role, level });
  };
  const columns: TableColumn<UserPermissionItem>[] = [
    {
      id: 'permission',
      header: t('permissions.permission'),
      isRowHeader: true,
      cell: (item) => item.permission,
    },
    {
      id: 'source',
      header: t('permissions.source'),
      cell: (item) => (
        <Stack gap="xs">
          {item.sources.map((source) => (
            <Text key={`${source.role} ${source.unitId ?? ''}`}>{describe(source)}</Text>
          ))}
        </Stack>
      ),
    },
  ];
  return (
    <Table
      testId="user-permissions"
      caption={t('permissions.title')}
      columns={columns}
      rows={permissions}
      getRowId={(item) => item.permission}
      emptyState={<EmptyState title={t('permissions.empty')} />}
    />
  );
}
