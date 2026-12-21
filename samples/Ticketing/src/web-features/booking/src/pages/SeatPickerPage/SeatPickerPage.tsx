import { isApiProblem, useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { useRouteParams } from '@moderato-dev/shell';
import { Alert, Badge, Button, Card, Checkbox, Form, PageHeader, Select, Stack, Text } from '@moderato-dev/ui-contracts';
import { useQueryClient, useSuspenseQuery } from '@tanstack/react-query';
import { useNavigate } from '@tanstack/react-router';
import { useState } from 'react';
import { getPerformanceQuery } from '@ticketing/api/catalog';
import type * as Model from '@ticketing/api/model';
import { getSeatMapQuery, placeOrderMutation, reservationsQueries } from '@ticketing/api/reservations';
import { formatMoney, problemText } from '../../lib/format.js';
import { orderRoute, seatPickerRoute as route } from '../../routes.js';

type TicketType = Model.ReservationsTicketType;
type Seat = Model.SeatMapSeat;

/** The most seats one order may hold. */
const maxSeats = 8;

const groupBySeatMap = (seats: readonly Seat[]) => {
  const zones = new Map<string, Map<string, Seat[]>>();
  for (const seat of seats) {
    const rows = zones.get(seat.zone) ?? new Map<string, Seat[]>();
    rows.set(seat.row, [...(rows.get(seat.row) ?? []), seat]);
    zones.set(seat.zone, rows);
  }
  return zones;
};

export function SeatPickerPage() {
  const { t, language } = useTranslation('booking');
  const { performanceId } = useRouteParams(route);
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const { data: performance } = useSuspenseQuery(getPerformanceQuery(performanceId));
  const { data: seatMap } = useSuspenseQuery({ ...getSeatMapQuery(performanceId), refetchInterval: 15_000 });
  const [selection, setSelection] = useState<Record<string, TicketType>>({});
  const [problem, setProblem] = useState<{ conflict: boolean; detail: string } | undefined>();
  const hold = useApiMutation(placeOrderMutation());

  const price = (zone: string, type: TicketType) => seatMap.prices.find((p) => p.zone === zone && p.ticketType === type)?.priceInCents ?? 0;
  const typesOf = (zone: string) => seatMap.prices.filter((p) => p.zone === zone).map((p) => p.ticketType);
  // A seat that is no longer free (after a refresh) drops out of the selection.
  const chosen = seatMap.seats.filter((s) => s.state === 'Free' && s.seat in selection);
  const atMax = chosen.length >= maxSeats;
  const total = chosen.reduce((sum, s) => sum + price(s.zone, selection[s.seat] ?? 'Adult'), 0);

  const toggle = (seat: Seat, isSelected: boolean) => {
    setProblem(undefined);
    setSelection((current) => {
      const rest = Object.fromEntries(Object.entries(current).filter(([label]) => label !== seat.seat));
      return isSelected ? { ...rest, [seat.seat]: typesOf(seat.zone)[0] ?? 'Adult' } : rest;
    });
  };

  const submit = async () => {
    setProblem(undefined);
    try {
      const placed = await hold.mutateAsync({
        performanceId,
        seats: chosen.map((s) => ({ seat: s.seat, ticketType: selection[s.seat] ?? 'Adult' })),
      });
      await navigate({ to: orderRoute.fullPath, params: { orderId: placed.orderId } });
    } catch (error) {
      const conflict = isApiProblem(error) && error.status === 409;
      setProblem({ conflict, detail: problemText(error, '') });
      if (conflict) await queryClient.invalidateQueries({ queryKey: reservationsQueries.key('getSeatMap') });
    }
  };

  return (
    <Stack gap="lg">
      <PageHeader
        title={performance.title}
        description={t('picker.description', { max: maxSeats })}
        breadcrumbs={[{ label: performance.title, to: `/catalog/${performanceId}` }, { label: t('picker.seatMap') }]}
      />
      <Stack direction="row" align="center">
        <Badge tone="info">{t('picker.priceLevel', { level: t(`priceLevel.${seatMap.priceLevel}`) })}</Badge>
        {atMax ? <Text tone="warning">{t('picker.max', { max: maxSeats })}</Text> : null}
      </Stack>
      {problem ? (
        <Alert tone="danger" live="assertive" testId={problem.conflict ? 'seats-taken' : 'hold-failed'}>
          {problem.conflict ? t('picker.conflict') : null} {problem.detail}
        </Alert>
      ) : null}
      <Form aria-label={t('picker.seatMap')} onSubmit={() => void submit()}>
        <Stack gap="lg">
          {[...groupBySeatMap(seatMap.seats)].map(([zone, rows]) => (
            <Card key={zone} title={zone} headingLevel={2}>
              <Stack gap="md">
                {[...rows].map(([row, seats]) => (
                  <Stack key={row} direction="row" wrap align="center">
                    <Text tone="muted">{t('picker.row', { row })}</Text>
                    {seats.map((seat) => (
                      <Checkbox
                        key={seat.seat}
                        name={`seat-${seat.seat}`}
                        testId={`seat-${seat.seat}`}
                        label={t(`seat.${seat.state}`, { seat: seat.seat })}
                        isSelected={chosen.includes(seat)}
                        isDisabled={seat.state !== 'Free' || (atMax && !chosen.includes(seat))}
                        onChange={(isSelected) => { toggle(seat, isSelected); }}
                      />
                    ))}
                  </Stack>
                ))}
              </Stack>
            </Card>
          ))}
          {chosen.length > 0 ? (
            <Card title={t('picker.selection')} headingLevel={2}>
              <Stack gap="md">
                {chosen.map((seat) => (
                  <Select
                    key={seat.seat}
                    name={`ticket-${seat.seat}`}
                    testId={`ticket-type-${seat.seat}`}
                    label={t('picker.ticketType', { seat: seat.seat })}
                    value={selection[seat.seat] ?? null}
                    options={typesOf(seat.zone).map((type) => ({
                      value: type,
                      label: `${t(`ticketType.${type}`)} · ${formatMoney(language, price(seat.zone, type), 'EUR')}`,
                    }))}
                    onChange={(type) => { setSelection((current) => ({ ...current, [seat.seat]: (type ?? 'Adult') as TicketType })); }}
                  />
                ))}
                <Text weight="bold">{t('picker.total', { amount: formatMoney(language, total) })}</Text>
              </Stack>
            </Card>
          ) : null}
          <Stack direction="row">
            <Button type="submit" isDisabled={chosen.length === 0} isPending={hold.isPending} testId="hold-seats">
              {t('picker.hold')}
            </Button>
          </Stack>
        </Stack>
      </Form>
    </Stack>
  );
}
