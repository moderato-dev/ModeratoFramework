import { useFormat, useTranslation } from '@moderato-dev/i18n';
import { Authorized, useRouteParams } from '@moderato-dev/shell';
import type { TableColumn } from '@moderato-dev/ui-contracts';
import {
  StatusBadge,
  DescriptionList,
  Link,
  PageHeader,
  Stack,
  Table,
  Text,
} from '@moderato-dev/ui-contracts/components';
import { useSuspenseQuery } from '@tanstack/react-query';
import { getPerformanceQuery } from '@ticketing/api/catalog';
import { currency } from '@ticketing/shared';
import { catalogDetailRoute as route } from '../../routes.js';

export function CatalogDetailPage() {
  const { t } = useTranslation('catalog');
  const { money } = useFormat();
  const { performanceId } = useRouteParams(route);
  const { data } = useSuspenseQuery(getPerformanceQuery(performanceId));
  const columns: TableColumn<(typeof data.prices)[number]>[] = [
    { id: 'zone', header: t('prices.zone'), isRowHeader: true, cell: (p) => p.zone },
    {
      id: 'ticketType',
      header: t('prices.ticketType'),
      cell: (p) => t(`ticketType.${p.ticketType}`),
    },
    {
      id: 'price',
      header: t('prices.price'),
      align: 'end',
      cell: (p) => money(p.priceInCents, currency),
    },
  ];
  return (
    <Stack gap="lg">
      <PageHeader
        title={data.title}
        breadcrumbs={[{ label: t('title'), to: '/catalog' }, { label: data.title }]}
        actions={
          data.state === 'OnSale' ? (
            <Authorized permission="reservations.orders.place">
              <Link
                to={`/booking/performances/${data.performanceId}`}
                variant="standalone"
                testId="choose-seats"
              >
                {t('chooseSeats')}
              </Link>
            </Authorized>
          ) : null
        }
      />
      <DescriptionList
        items={[
          { term: t('detail.starts'), description: t('starts', { when: new Date(data.startsAt) }) },
          { term: t('detail.ends'), description: t('starts', { when: new Date(data.endsAt) }) },
          {
            term: t('detail.state'),
            description: (
              <StatusBadge kind={data.state === 'OnSale' ? 'active' : 'inactive'}>
                {t(`state.${data.state}`)}
              </StatusBadge>
            ),
          },
        ]}
      />
      {data.prices.length === 0 ? (
        <Text tone="muted">{t('prices.empty')}</Text>
      ) : (
        <Table
          caption={t('prices.title')}
          columns={columns}
          rows={data.prices}
          getRowId={(p) => `${p.zone}/${p.ticketType}`}
        />
      )}
    </Stack>
  );
}
