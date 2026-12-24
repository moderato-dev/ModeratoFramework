import type * as Model from '@ticketing/api/catalog';

// One zone of `rows` rows (A, B, …) with `seatsPerRow` seats each (A1, A2, …): seat labels are unique within the hall.
export const zoneOf = (name: string, rows: number, seatsPerRow: number): Model.ZoneLayout => ({
  name,
  rows: Array.from({ length: rows }, (_, r) => {
    const label = String.fromCharCode(65 + r);
    return {
      label,
      seats: Array.from({ length: seatsPerRow }, (_s, s) => `${label}${String(s + 1)}`),
    };
  }),
});
