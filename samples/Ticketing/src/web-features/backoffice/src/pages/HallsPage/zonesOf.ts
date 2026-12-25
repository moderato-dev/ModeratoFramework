import type * as Model from '@ticketing/api/catalog';

export interface ZoneSize {
  name: string;
  rows: number;
  seatsPerRow: number;
}

// Rows are lettered on over the zones (A, B in the first, C in the second): seat labels are unique within the hall.
export const zonesOf = (zones: readonly ZoneSize[]): Model.ZoneLayout[] => {
  let row = 0;
  return zones.map(({ name, rows, seatsPerRow }) => ({
    name,
    rows: Array.from({ length: rows }, () => {
      const label = String.fromCharCode(65 + row++);
      return {
        label,
        seats: Array.from({ length: seatsPerRow }, (_, seat) => `${label}${String(seat + 1)}`),
      };
    }),
  }));
};
