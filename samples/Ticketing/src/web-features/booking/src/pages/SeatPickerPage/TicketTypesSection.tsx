import { useFormat, useTranslation } from '@moderato-dev/i18n';
import { Card, Select, Stack, Text } from '@moderato-dev/ui-contracts';
import type * as Model from '@ticketing/api/model';
import { currency } from '../../lib/constants.js';

type TicketType = Model.ReservationsTicketType;
type Seat = Model.SeatMapSeat;

interface Props {
  chosen: readonly Seat[];
  selection: Readonly<Record<string, TicketType>>;
  typesOf: (zone: string) => TicketType[];
  price: (zone: string, type: TicketType) => number;
  onChange: (seat: Seat, type: TicketType) => void;
}

/** A ticket type per chosen seat, with its price, and the total. */
export function TicketTypesSection({ chosen, selection, typesOf, price, onChange }: Props) {
  const { t } = useTranslation('booking');
  const { money } = useFormat();
  const total = chosen.reduce((sum, s) => sum + price(s.zone, selection[s.seat] ?? 'Adult'), 0);
  return (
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
              label: `${t(`ticketType.${type}`)} · ${money(price(seat.zone, type), currency)}`,
            }))}
            onChange={(type) => { onChange(seat, (type ?? 'Adult') as TicketType); }}
          />
        ))}
        <Text weight="bold">{t('picker.total', { amount: money(total, currency) })}</Text>
      </Stack>
    </Card>
  );
}
