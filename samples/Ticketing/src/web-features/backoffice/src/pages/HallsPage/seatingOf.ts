import type { TreeNode } from '@moderato-dev/ui-contracts';
import type * as Model from '@ticketing/api/catalog';

/** Zones, their rows and seats as a tree; a group shows how many seats it has. */
export const seatingOf = (zones: readonly Model.ZoneLayout[]): TreeNode[] =>
  zones.map((zone) => ({
    id: zone.name,
    label: zone.name,
    detail: String(zone.rows.reduce((count, row) => count + row.seats.length, 0)),
    children: zone.rows.map((row) => ({
      id: `${zone.name}/${row.label}`,
      label: row.label,
      detail: String(row.seats.length),
      children: row.seats.map((seat) => ({
        id: `${zone.name}/${row.label}/${seat}`,
        label: seat,
      })),
    })),
  }));
