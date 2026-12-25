import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { usePage } from '@moderato-dev/shell';
import type { TableColumn } from '@moderato-dev/ui-contracts';
import { Button, EmptyState, Pagination, Table } from '@moderato-dev/ui-contracts/components';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import {
  authorizationServerQueries,
  type ApplicationItem,
} from '../api/generated/authorization-server/index.js';
import { adminApi, useCanEnd, type AdminReach } from '../lib/reach.js';
import { ApplicationName } from './ApplicationName.js';
import { ConfirmDialog } from './ConfirmDialog.js';

/** Per product: how many connections it has, and one button to end them all. */
export function ApplicationsTable({ reach }: { reach: AdminReach }) {
  const { t } = useTranslation('authorization-server');
  const { page, setPage, existing } = usePage();
  const { data: loaded } = useQuery({
    ...adminApi[reach].applications({ Page: page, PageSize: 100 }),
    placeholderData: keepPreviousData,
  });
  const data = existing(loaded);
  const canEnd = useCanEnd(reach);
  const [asked, setAsked] = useState<ApplicationItem | null>(null);
  const end = useApiMutation(adminApi[reach].endAll(), {
    invalidates: [authorizationServerQueries.all()],
  });
  const close = () => {
    end.reset();
    setAsked(null);
  };
  const nameOf = ({ displayName, clientId }: ApplicationItem) => displayName ?? clientId;
  const columns: TableColumn<ApplicationItem>[] = [
    {
      id: 'application',
      header: t('column.application'),
      isRowHeader: true,
      cell: (item) => <ApplicationName application={item} />,
    },
    {
      id: 'kind',
      header: t('column.kind'),
      cell: (item) => t(`applications.kind.${item.kind}`),
    },
    { id: 'connections', header: t('column.connections'), cell: (item) => item.connections },
  ];
  if (canEnd) {
    columns.push({
      id: 'action',
      header: t('column.action'),
      cell: (item) =>
        item.connections > 0 ? (
          <Button
            size="sm"
            variant="secondary"
            testId={`end-all-${item.clientId}`}
            aria-label={t('connections.endAllNamed', { name: nameOf(item) })}
            onPress={() => {
              setAsked(item);
            }}
          >
            {t('connections.endAll')}
          </Button>
        ) : null,
    });
  }
  return (
    <>
      <Table
        testId="applications"
        caption={t('applications.title')}
        columns={columns}
        rows={data?.items ?? []}
        isLoading={!data}
        getRowId={(item) => item.clientId}
        selectionMode="none"
        emptyState={<EmptyState title={t('applications.empty')} />}
      />
      {data && data.totalPages > 1 ? (
        <Pagination {...data} testId="applications-pagination" onPageChange={setPage} />
      ) : null}
      {asked ? (
        <ConfirmDialog
          title={t('connections.endAllNamed', { name: nameOf(asked) })}
          consequence={t('connections.endAllConsequence', { count: asked.connections })}
          confirm={t('connections.endAll')}
          error={end.error}
          isPending={end.isPending}
          onConfirm={() => {
            end.mutate({ clientId: asked.clientId }, { onSuccess: close });
          }}
          onClose={close}
        />
      ) : null}
    </>
  );
}
