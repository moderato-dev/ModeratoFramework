import { DateTimeField } from '@moderato-dev/ui-contracts/components';
import { screen, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { useState } from 'react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { renderUi } from '../../testing/render.js';

const segment = (name: RegExp) => screen.getByRole('spinbutton', { name });

function Starts({ onChange }: { onChange: (value: string | null) => void }) {
  const [value, setValue] = useState<string | null>(null);
  return (
    <DateTimeField
      name="starts"
      label="Starts"
      value={value}
      onChange={(next) => {
        setValue(next);
        onChange(next);
      }}
    />
  );
}

describe('DateTimeField in Brussels', () => {
  const onChange = vi.fn();
  beforeEach(() => {
    vi.stubEnv('TZ', 'Europe/Brussels');
    onChange.mockReset();
  });
  afterEach(() => {
    vi.unstubAllEnvs();
  });

  it('shows an instant as local date and time, and reports an edit as an instant', async () => {
    renderUi(
      <DateTimeField
        name="starts"
        label="Starts"
        value="2026-12-10T19:00:00Z"
        onChange={onChange}
      />,
    );
    const group = screen.getByRole('group', { name: 'Starts' });
    const hour = within(group).getByRole('spinbutton', { name: /hour/i });
    expect(hour).toHaveAttribute('aria-valuetext', '8 PM');
    await userEvent.click(hour);
    await userEvent.keyboard('{ArrowUp}');
    expect(onChange).toHaveBeenLastCalledWith('2026-12-10T20:00:00.000Z');
  });

  it('accepts an instant with an offset', () => {
    renderUi(
      <DateTimeField
        name="starts"
        label="Starts"
        value="2026-07-01T20:30:00+02:00"
        onChange={onChange}
      />,
    );
    expect(segment(/hour/i)).toHaveAttribute('aria-valuetext', '8 PM');
    expect(segment(/minute/i)).toHaveAttribute('aria-valuenow', '30');
  });

  it('reports typed text once it is complete, with the summer time of that day', async () => {
    renderUi(<Starts onChange={onChange} />);
    await userEvent.click(segment(/month/i));
    await userEvent.keyboard('07012027');
    expect(onChange).not.toHaveBeenCalled();
    await userEvent.keyboard('0830P');
    expect(onChange).toHaveBeenLastCalledWith('2027-07-01T18:30:00.000Z');
  });

  it('starts at midnight when only a day is chosen in the calendar', async () => {
    renderUi(<Starts onChange={onChange} />);
    await userEvent.click(screen.getByRole('button', { name: /Pick a date/i }));
    await userEvent.keyboard('{Enter}');
    await userEvent.keyboard('{Escape}');
    const midnight = new Date();
    midnight.setHours(0, 0, 0, 0);
    expect(onChange).toHaveBeenLastCalledWith(midnight.toISOString());
  });
});
