import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { FormProblem } from '@moderato-dev/shell';
import type { TableColumn, TableProps } from '@moderato-dev/ui-contracts';
import { Button, EmptyState, Stack, Table } from '@moderato-dev/ui-contracts/components';
import {
  authorizationServerQueries,
  type ConnectionItem,
} from '../api/generated/authorization-server/index.js';
import { endConnectionOf, useCanEnd, type Reach } from '../lib/reach.js';
import { ApplicationName } from './ApplicationName.js';

interface ConnectionsTableProps extends Pick<
  TableProps<ConnectionItem>,
  'filters' | 'isLoading' | 'onClearFilters'
> {
  reach: Reach;
  connections: readonly ConnectionItem[];
}

export function ConnectionsTable({ reach, connections, ...table }: ConnectionsTableProps) {
  const { t } = useTranslation('authorization-server');
  const canEnd = useCanEnd(reach);
  const end = useApiMutation(({ id }: { id: string }, init) => endConnectionOf[reach](id, init), {
    invalidates: [authorizationServerQueries.all()],
  });
  const columns: TableColumn<ConnectionItem>[] = [
    {
      id: 'application',
      header: t('column.application'),
      isRowHeader: true,
      cell: (item) => <ApplicationName application={item} />,
    },
    {
      id: 'permissions',
      header: t('column.permissions'),
      cell: (item) => item.permissionGroups.join(', '),
    },
    {
      id: 'connectedAt',
      header: t('column.connectedAt'),
      cell: (item) => t('at', { at: new Date(item.connectedAt) }),
    },
  ];
  if (reach !== 'own') {
    columns.splice(1, 0, {
      id: 'user',
      header: t('column.user'),
      cell: (item) => item.userName ?? item.userId,
    });
  }
  // One organisation needs no column; an app without organisations has no names.
  if (reach !== 'tenant' && connections.some((item) => item.tenantName !== null)) {
    columns.push({
      id: 'tenant',
      header: t('column.tenant'),
      cell: (item) => item.tenantName ?? '',
    });
  }
  if (canEnd) {
    columns.push({
      id: 'action',
      header: t('column.action'),
      cell: (item) => (
        <Button
          size="sm"
          variant="secondary"
          testId={`end-${item.connectionId}`}
          aria-label={t('connections.endNamed', { name: item.displayName ?? item.clientId })}
          isDisabled={end.isPending}
          onPress={() => {
            end.mutate({ id: item.connectionId });
          }}
        >
          {t('connections.end')}
        </Button>
      ),
    });
  }
  return (
    <Stack gap="sm">
      <FormProblem error={end.error} testId="connections-problem" />
      <Table
        {...table}
        testId="connections"
        caption={t('connections.title')}
        columns={columns}
        rows={connections}
        getRowId={(item) => item.connectionId}
        selectionMode="none"
        emptyState={<EmptyState title={t('connections.empty')} />}
      />
    </Stack>
  );
}
