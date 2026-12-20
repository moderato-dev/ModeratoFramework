/** The feature in a test app, with a fake backend: shared by the page tests. */
import { createI18n } from '@moderato-dev/i18n';
import { testApp } from '@moderato-dev/shell/testing';
import { tailwindComponents } from '@moderato-dev/ui-tailwind';
import { render, screen } from '@testing-library/react';
import { bookingFeature, bookingMessages } from '../src/index.js';
import { createBackend, orderOf, seatMapOf, type FakeState } from './backend.js';

export function newState(overrides: Partial<FakeState> = {}): FakeState {
  return { seatMap: seatMapOf({ A3: 'Held', A4: 'Sold' }), order: orderOf(), payment: undefined, orders: [], ...overrides };
}

export async function renderAt(path: string, state: FakeState, language = 'en') {
  const backend = createBackend(state);
  const i18n = await createI18n({ language, namespaces: [bookingMessages] });
  const app = testApp({
    features: [bookingFeature],
    components: tailwindComponents,
    fetch: backend.fetch,
    path,
    i18n,
    user: { id: 'buyer-1', name: 'Bob', email: 'bob@globex.example', permissions: ['reservations.orders.place', 'catalog.read'] },
  });
  render(app.element);
  return { ...app, backend };
}

export const seatBox = (label: string) => screen.findByRole('checkbox', { name: new RegExp(`^${label}\\b`) });
