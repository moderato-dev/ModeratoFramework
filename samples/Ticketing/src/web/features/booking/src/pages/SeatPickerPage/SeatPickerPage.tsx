import { httpStatus, useApiMutation, type ApiProblem } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { FormProblem, useRouteParams } from '@moderato-dev/shell';
import {
  Badge,
  Button,
  Form,
  PageHeader,
  Stack,
  Text,
} from '@moderato-dev/ui-contracts/components';
import { useQueryClient, useSuspenseQuery } from '@tanstack/react-query';
import { useNavigate } from '@tanstack/react-router';
import { useState } from 'react';
import { getPerformanceQuery } from '@ticketing/api/catalog';
import type * as Model from '@ticketing/api/reservations';
import {
  getSeatMapQuery,
  placeOrderMutation,
  reservationsQueries,
} from '@ticketing/api/reservations';
import { seatMapRefreshInterval } from '../../lib/constants.js';
import { orderRoute, seatPickerRoute as route } from '../../routes.js';
import { SeatMapSection } from './SeatMapSection.js';
import { TicketTypesSection } from './TicketTypesSection.js';

const isTaken = (error: ApiProblem | null) => error?.status === httpStatus.conflict;

type TicketType = Model.TicketType;
type Seat = Model.SeatMapSeat;

export function SeatPickerPage() {
  const { t } = useTranslation('booking');
  const { performanceId } = useRouteParams(route);
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const { data: performance } = useSuspenseQuery(getPerformanceQuery(performanceId));
  const { data: seatMap } = useSuspenseQuery({
    ...getSeatMapQuery(performanceId),
    refetchInterval: seatMapRefreshInterval,
  });
  const [selection, setSelection] = useState<Record<string, TicketType>>({});
  const hold = useApiMutation(placeOrderMutation(), {
    // Taken meanwhile: show the seats as they are now.
    onError: (error) =>
      isTaken(error)
        ? queryClient.invalidateQueries({ queryKey: reservationsQueries.key('getSeatMap') })
        : undefined,
  });
  const isConflict = isTaken(hold.error);

  const price = (zone: string, type: TicketType) =>
    seatMap.prices.find((p) => p.zone === zone && p.ticketType === type)?.priceInCents ?? 0;
  const typesOf = (zone: string) =>
    seatMap.prices.filter((p) => p.zone === zone).map((p) => p.ticketType);
  // A seat that is no longer free (after a refresh) drops out of the selection.
  const chosen = seatMap.seats.filter((s) => s.state === 'Free' && s.seat in selection);
  const maxSeats = seatMap.maxSeatsPerOrder;
  const atMax = chosen.length >= maxSeats;

  const toggle = (seat: Seat, isSelected: boolean) => {
    hold.reset();
    setSelection((current) => {
      const rest = Object.fromEntries(
        Object.entries(current).filter(([label]) => label !== seat.seat),
      );
      return isSelected ? { ...rest, [seat.seat]: typesOf(seat.zone)[0] ?? 'Adult' } : rest;
    });
  };

  const submit = () => {
    hold.mutate(
      {
        performanceId,
        seats: chosen.map((s) => ({ seat: s.seat, ticketType: selection[s.seat] ?? 'Adult' })),
      },
      {
        onSuccess: (placed) => {
          void navigate({ to: orderRoute.fullPath, params: { orderId: placed.orderId } });
        },
      },
    );
  };

  return (
    <Stack gap="lg">
      <PageHeader
        title={performance.title}
        description={t('picker.description', { max: maxSeats })}
        breadcrumbs={[
          { label: performance.title, to: `/catalog/${performanceId}` },
          { label: t('picker.seatMap') },
        ]}
      />
      <Stack direction="row" align="center">
        <Badge tone="info" testId="price-level">
          {t('picker.priceLevel', { level: t(`priceLevel.${seatMap.priceLevel}`) })}
        </Badge>
        {atMax ? (
          <Text tone="warning" testId="max-seats">
            {t('picker.max', { max: maxSeats })}
          </Text>
        ) : null}
      </Stack>
      <FormProblem
        error={hold.error}
        {...(isConflict
          ? { title: t('picker.conflict'), testId: 'seats-taken' }
          : { testId: 'hold-failed' })}
      />
      <Form aria-label={t('picker.seatMap')} onSubmit={submit}>
        <Stack gap="lg">
          <SeatMapSection seats={seatMap.seats} chosen={chosen} atMax={atMax} onToggle={toggle} />
          {chosen.length > 0 ? (
            <TicketTypesSection
              chosen={chosen}
              selection={selection}
              typesOf={typesOf}
              price={price}
              onChange={(seat, type) => {
                setSelection((current) => ({ ...current, [seat.seat]: type }));
              }}
            />
          ) : null}
          <Stack direction="row">
            <Button
              type="submit"
              isDisabled={chosen.length === 0}
              isPending={hold.isPending}
              testId="hold-seats"
            >
              {t('picker.hold')}
            </Button>
          </Stack>
        </Stack>
      </Form>
    </Stack>
  );
}
