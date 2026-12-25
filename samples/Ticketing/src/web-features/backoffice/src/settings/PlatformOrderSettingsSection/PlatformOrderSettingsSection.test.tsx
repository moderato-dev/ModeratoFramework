import { screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { renderSettings } from '../../../test/settings.js';

const byApp = {
  maxSeatsPerOrder: 8,
  maxSeatsPerOrderOrigin: { setIn: 'App', lockedBy: null },
  highestMaxSeatsPerOrder: null,
  isLocked: false,
};
const byPlatform = {
  maxSeatsPerOrder: 5,
  maxSeatsPerOrderOrigin: { setIn: 'Platform', lockedBy: null },
  highestMaxSeatsPerOrder: 6,
  isLocked: true,
};

const path = '/platform-settings/orders';
const seats = () => screen.findByTestId('order-settings-seats');
const save = () => userEvent.click(screen.getByTestId('order-settings-save'));

describe('The order settings of the platform', () => {
  it('lock the setting without making the default of the app their own', async () => {
    const { saved } = await renderSettings(path, byApp);
    expect(await seats()).toHaveAccessibleDescription(
      'For every organisation without a number of its own. Default of the app.',
    );

    await userEvent.click(screen.getByTestId('order-settings-lock'));
    await save();

    await waitFor(() => {
      expect(saved).toEqual([
        { maxSeatsPerOrder: null, highestMaxSeatsPerOrder: null, isLocked: true },
      ]);
    });
  });

  it('follow the app again and keep the limit and the lock', async () => {
    const { saved } = await renderSettings(path, byPlatform);

    await userEvent.click(await screen.findByTestId('order-settings-default'));

    await waitFor(() => {
      expect(saved).toEqual([
        { maxSeatsPerOrder: null, highestMaxSeatsPerOrder: 6, isLocked: true },
      ]);
    });
  });

  it('refuse a default above the limit, in the field', async () => {
    const { saved } = await renderSettings(path, byPlatform);
    await userEvent.clear(await seats());
    await userEvent.type(await seats(), '7{Enter}');

    await waitFor(async () => {
      expect(await seats()).toHaveAccessibleDescription(/cannot be more than/);
    });
    expect(saved).toEqual([]);
  });

  it.each([
    ['nearest', 'Nearest'],
    ['reset', 'Reset'],
  ])('ask what happens to organisations above the limit: %s', async (button, correction) => {
    const { saved } = await renderSettings(path, byPlatform, (body) =>
      'correction' in body
        ? {}
        : { status: 409, body: { messageKey: 'settings.correction-required' } },
    );
    const highest = await screen.findByTestId('order-settings-highest');
    await userEvent.clear(highest);
    await userEvent.type(highest, '5');
    await save();

    await waitFor(() => {
      expect(screen.getByTestId('correct-tenants')).toHaveTextContent(
        '3 organisations allow more than 5 seats in one order.',
      );
    });
    expect(screen.queryByTestId('order-settings-problem')).not.toBeInTheDocument();
    await userEvent.click(screen.getByTestId(`correct-${button}`));

    const change = { maxSeatsPerOrder: 5, highestMaxSeatsPerOrder: 5, isLocked: true };
    await waitFor(() => {
      expect(saved).toEqual([change, { ...change, correction }]);
    });
    await waitFor(() => {
      expect(screen.queryByTestId('correct-tenants')).not.toBeInTheDocument();
    });
  });
});
