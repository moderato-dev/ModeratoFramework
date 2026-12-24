import { DateField } from '@moderato-dev/ui-contracts/components';
import { screen, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { renderUi } from '../../testing/render.js';

describe('DateField', () => {
  it('shows an ISO date as locale segments and reports edits as ISO', async () => {
    const onChange = vi.fn();
    renderUi(<DateField name="from" label="Start date" value="2026-12-10" onChange={onChange} />);
    const group = screen.getByRole('group', { name: 'Start date' });
    const year = within(group).getByRole('spinbutton', { name: /year/i });
    expect(year).toHaveAttribute('aria-valuenow', '2026');
    await userEvent.click(year);
    await userEvent.keyboard('{ArrowUp}');
    expect(onChange).toHaveBeenCalledWith('2027-12-10');
  });

  it('offers a calendar button', () => {
    renderUi(<DateField name="from" label="Start date" value={null} onChange={vi.fn()} />);
    expect(screen.getByRole('button', { name: /Pick a date/i })).toBeInTheDocument();
  });
});
