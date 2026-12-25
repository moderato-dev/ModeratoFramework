import { useFormat, useTranslation } from '@moderato-dev/i18n';
import type { TableColumn } from '@moderato-dev/ui-contracts';
import { Table } from '@moderato-dev/ui-contracts/components';
import type * as Model from '@ticketing/api/reservations';

type Order = Model.OrderResponse;

export function OrderLinesTable({ order }: { order: Order }) {
  const { t } = useTranslation('booking');
  const { money } = useFormat();
  const columns: TableColumn<Order['lines'][number]>[] = [
    {
      id: 'seat',
      header: t('order.column.seat'),
      isRowHeader: true,
      cell: (l) => `${l.seat} (${l.row})`,
    },
    { id: 'zone', header: t('order.column.zone'), cell: (l) => l.zone },
    {
      id: 'ticketType',
      header: t('order.column.ticketType'),
      cell: (l) => t(`ticketType.${l.ticketType}`),
    },
    {
      id: 'price',
      header: t('order.column.price'),
      align: 'end',
      cell: (l) => money(l.unitPriceInCents, order.currency),
    },
  ];
  return (
    <Table
      caption={t('order.seats')}
      columns={columns}
      rows={order.lines}
      getRowId={(l) => l.seat}
    />
  );
}
