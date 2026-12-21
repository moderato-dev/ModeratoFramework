import type { Page } from '@playwright/test';
import { HallsPage } from './pages/HallsPage.js';

/** Layers 2 and 3: the actions and flows of the back office. */

export interface Hall {
  name: string;
  zone: string;
  rows: number;
  seatsPerRow: number;
}

/** Creates a hall of one zone in the back office. */
export async function createHall(page: Page, hall: Hall): Promise<HallsPage> {
  const halls = new HallsPage(page);
  await halls.name.fill(hall.name);
  await halls.zone.fill(hall.zone);
  await halls.rows.fill(String(hall.rows));
  await halls.seatsPerRow.fill(String(hall.seatsPerRow));
  await halls.create.click();
  return halls;
}
