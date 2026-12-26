import { screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { renderSettings } from '../../../test/settings.js';

const byTenant = {
  maxSeatsPerOrder: 6,
  highestMaxSeatsPerOrder: 10,
  maxSeatsPerOrderOrigin: { setIn: 'Tenant', lockedBy: null },
};
const byApp = {
  ...byTenant,
  maxSeatsPerOrder: 8,
  maxSeatsPerOrderOrigin: { setIn: 'App', lockedBy: null },
};
const locked = {
  ...byTenant,
  maxSeatsPerOrder: 4,
  maxSeatsPerOrderOrigin: { setIn: 'Platform', lockedBy: 'Platform' },
};

const seats = () => screen.findByTestId('order-settings-seats');

describe('The order settings of an organisation', () => {
  it('show the value and where it comes from', async () => {
    await renderSettings('/settings/orders', byApp);

    expect(await seats()).toHaveValue('8');
    expect(await seats()).toHaveAccessibleDescription('At most 10. Default of the app.');
    expect(screen.queryByTestId('order-settings-default')).not.toBeInTheDocument();
  });

  it('are saved, and then come from the organisation', async () => {
    const { saved } = await renderSettings('/settings/orders', byApp, () => ({
      settings: byTenant,
    }));
    await userEvent.clear(await seats());
    await userEvent.type(await seats(), '6');

    await userEvent.click(screen.getByTestId('order-settings-save'));

    await waitFor(async () => {
      expect(await seats()).toHaveAccessibleDescription('At most 10. Set by your organisation.');
    });
    expect(saved).toEqual([{ maxSeatsPerOrder: 6 }]);
    expect(screen.getByTestId('order-settings-save')).toBeDisabled();
  });

  it('follow the default again', async () => {
    const { saved } = await renderSettings('/settings/orders', byTenant, () => ({
      settings: byApp,
    }));

    await userEvent.click(await screen.findByTestId('order-settings-default'));

    await waitFor(async () => {
      expect(await seats()).toHaveValue('8');
    });
    expect(saved).toEqual([{ maxSeatsPerOrder: null }]);
  });

  it('refuse more than the platform allows, in the field', async () => {
    const { saved } = await renderSettings('/settings/orders', byTenant);
    await userEvent.clear(await seats());
    await userEvent.type(await seats(), '11{Enter}');

    await waitFor(async () => {
      expect(await seats()).toHaveAccessibleDescription(/Enter a whole number from 1 to 10\./);
    });
    expect(saved).toEqual([]);
  });

  it('are read-only with the reason when the platform locked them', async () => {
    await renderSettings('/settings/orders', locked);

    expect(await seats()).toHaveAttribute('readonly');
    expect(await seats()).toHaveAccessibleDescription(
      'At most 10. Set by the platform. The platform locked this setting: it is the same for every organisation.',
    );
    expect(screen.queryByTestId('order-settings-save')).not.toBeInTheDocument();
  });
});
