import { NumberField } from '@moderato-dev/ui-contracts/components';
import { screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { useState } from 'react';
import { describe, expect, it, vi } from 'vitest';
import { renderUi } from '../../testing/render.js';

describe('NumberField', () => {
  it('parses the typed number on blur and reports null when emptied', async () => {
    const onChange = vi.fn();
    function Harness() {
      const [value, setValue] = useState<number | null>(5);
      return (
        <NumberField
          name="amount"
          label="Amount"
          value={value}
          onChange={(v) => {
            onChange(v);
            setValue(v);
          }}
        />
      );
    }
    renderUi(<Harness />);
    const input = screen.getByRole('textbox', { name: 'Amount' });
    await userEvent.clear(input);
    await userEvent.tab();
    expect(onChange).toHaveBeenLastCalledWith(null);
    await userEvent.type(input, '1234');
    await userEvent.tab();
    expect(onChange).toHaveBeenLastCalledWith(1234);
  });

  it('with an error is invalid and shows it', () => {
    renderUi(
      <NumberField
        name="amount"
        label="Amount"
        value={null}
        onChange={vi.fn()}
        error="Enter an amount."
      />,
    );
    expect(screen.getByRole('textbox', { name: 'Amount' })).toBeInvalid();
    expect(screen.getByText('Enter an amount.')).toBeVisible();
  });
});
