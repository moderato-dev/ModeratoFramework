import { Select } from '@moderato-dev/ui-contracts/components';
import { screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { renderUi } from '../../testing/render.js';

describe('Select', () => {
  const options = [
    { value: 'current', label: 'Current' },
    { value: 'savings', label: 'Savings' },
  ];

  it('offers a placeholder while nothing is chosen and reports the choice', async () => {
    const onChange = vi.fn();
    renderUi(
      <Select
        name="kind"
        label="Type"
        placeholder="Choose"
        options={options}
        value={null}
        onChange={onChange}
      />,
    );
    const select = screen.getByRole('combobox', { name: 'Type' });
    expect(select).toHaveDisplayValue('Choose');
    await userEvent.selectOptions(select, 'Savings');
    expect(onChange).toHaveBeenCalledWith('savings');
  });
});
