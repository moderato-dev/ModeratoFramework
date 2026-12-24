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

  describe('with limits', () => {
    const limited = (onChange: (value: number | null) => void) => {
      function Harness() {
        const [value, setValue] = useState<number | null>(null);
        return (
          <NumberField
            name="seats"
            label="Seats"
            value={value}
            onChange={(v) => {
              onChange(v);
              setValue(v);
            }}
            minValue={1}
            maxValue={50}
            step={1}
            testId="seats"
          />
        );
      }
      renderUi(<Harness />);
      return screen.getByTestId('seats');
    };

    it.each([
      ['above the maximum', '9999', '9,999', 9999],
      ['below the minimum', '0', '0', 0],
      ['between two steps', '2.5', '2.5', 2.5],
    ])('keeps a number %s on leaving the field', async (_, typed, shown, reported) => {
      const onChange = vi.fn();
      const input = limited(onChange);

      await userEvent.type(input, typed);
      await userEvent.tab();

      expect(onChange).toHaveBeenLastCalledWith(reported);
      expect(input).toHaveValue(shown);
    });

    it('keeps the number on Enter', async () => {
      const onChange = vi.fn();
      const input = limited(onChange);

      await userEvent.type(input, '9999{Enter}');

      expect(onChange).toHaveBeenLastCalledWith(9999);
      expect(input).toHaveValue('9,999');
    });

    it('leaves the message to the form: no browser text of its own', async () => {
      const input = limited(vi.fn());

      await userEvent.type(input, '9999');
      await userEvent.tab();

      expect(input).toBeValid();
      expect(input).not.toHaveAccessibleDescription();
    });

    it('stays within the limits with the arrow keys', async () => {
      const onChange = vi.fn();
      const input = limited(onChange);

      await userEvent.type(input, '50{ArrowUp}');
      await userEvent.tab();

      expect(onChange).toHaveBeenLastCalledWith(50);
    });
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
