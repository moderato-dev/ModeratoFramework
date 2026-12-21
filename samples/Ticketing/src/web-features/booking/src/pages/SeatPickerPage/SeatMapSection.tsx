import { useTranslation } from '@moderato-dev/i18n';
import { Card, Checkbox, Stack, Text } from '@moderato-dev/ui-contracts';
import type * as Model from '@ticketing/api/model';

type Seat = Model.SeatMapSeat;

const groupByZoneAndRow = (seats: readonly Seat[]) => {
  const zones = new Map<string, Map<string, Seat[]>>();
  for (const seat of seats) {
    const rows = zones.get(seat.zone) ?? new Map<string, Seat[]>();
    rows.set(seat.row, [...(rows.get(seat.row) ?? []), seat]);
    zones.set(seat.zone, rows);
  }
  return zones;
};

interface Props {
  seats: readonly Seat[];
  chosen: readonly Seat[];
  atMax: boolean;
  onToggle: (seat: Seat, isSelected: boolean) => void;
}

/** One card per zone, one checkbox per seat: free seats can be chosen up to the maximum. */
export function SeatMapSection({ seats, chosen, atMax, onToggle }: Props) {
  const { t } = useTranslation('booking');
  return [...groupByZoneAndRow(seats)].map(([zone, rows]) => (
    <Card key={zone} title={zone} headingLevel={2}>
      <Stack gap="md">
        {[...rows].map(([row, rowSeats]) => (
          <Stack key={row} direction="row" wrap align="center">
            <Text tone="muted">{t('picker.row', { row })}</Text>
            {rowSeats.map((seat) => (
              <Checkbox
                key={seat.seat}
                name={`seat-${seat.seat}`}
                testId={`seat-${seat.seat}`}
                label={t(`seat.${seat.state}`, { seat: seat.seat })}
                isSelected={chosen.includes(seat)}
                isDisabled={seat.state !== 'Free' || (atMax && !chosen.includes(seat))}
                onChange={(isSelected) => { onToggle(seat, isSelected); }}
              />
            ))}
          </Stack>
        ))}
      </Stack>
    </Card>
  ));
}
