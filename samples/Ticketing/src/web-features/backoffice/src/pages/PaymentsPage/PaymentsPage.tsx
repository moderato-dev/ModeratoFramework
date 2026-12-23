import { useFormat, useTranslation } from '@moderato-dev/i18n';
import { usePermission, useListSearch } from '@moderato-dev/shell';
import type { TableColumn } from '@moderato-dev/ui-contracts';
import {
  Badge,
  Button,
  EmptyState,
  PageHeader,
  Pagination,
  Stack,
  Table,
} from '@moderato-dev/ui-contracts/components';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import type * as Model from '@ticketing/api/model';
import { paymentStateTone } from '../../lib/paymentStateTone.js';
import { findPayments } from '../../queries.js';
import { paymentsRoute as route } from '../../routes.js';
import { RefundDialog } from './RefundDialog.js';

type Item = Model.PaymentListItem;

export function PaymentsPage() {
  const { t } = useTranslation('backoffice');
  const { money } = useFormat();
  const list = useListSearch(route);
  const canRefund = usePermission('payments.refund');
  const [refunding, setRefunding] = useState<Item | undefined>();
  const { data, isPending } = useQuery({
    ...findPayments(list.query),
    placeholderData: keepPreviousData,
  });
  const pages = list.pagination(data);
  const columns: TableColumn<Item>[] = [
    { id: 'order', header: t('payments.column.order'), isRowHeader: true, cell: (p) => p.orderId },
    {
      id: 'amount',
      header: t('payments.column.amount'),
      align: 'end',
      cell: (p) => money(p.amountInCents, p.currency),
    },
    {
      id: 'state',
      header: t('payments.column.state'),
      cell: (p) => (
        <Badge tone={paymentStateTone[p.state]} testId={`payment-status-${p.state}`}>
          {t(`payments.state.${p.state}`)}
        </Badge>
      ),
    },
    {
      id: 'started',
      header: t('payments.column.started'),
      cell: (p) => t('payments.started', { when: new Date(p.startedAt) }),
    },
    {
      id: 'actions',
      header: '',
      cell: (p) =>
        canRefund && p.state === 'Succeeded' ? (
          <Button
            size="sm"
            variant="secondary"
            onPress={() => {
              setRefunding(p);
            }}
            testId={`refund-${p.paymentId}`}
          >
            {t('refund.open')}
          </Button>
        ) : null,
    },
  ];
  return (
    <Stack gap="lg">
      <PageHeader title={t('payments.title')} description={t('payments.description')} />
      <Table
        {...list.table}
        caption={t('payments.title')}
        columns={columns}
        rows={data?.items ?? []}
        getRowId={(p) => p.paymentId}
        isLoading={isPending}
        emptyState={<EmptyState title={t('payments.empty')} />}
      />
      {pages ? <Pagination {...pages} /> : null}
      {refunding ? (
        <RefundDialog
          payment={refunding}
          onClose={() => {
            setRefunding(undefined);
          }}
        />
      ) : null}
    </Stack>
  );
}
