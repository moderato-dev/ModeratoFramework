import { Combobox } from '@moderato-dev/ui-contracts/components';
import { screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { renderUi } from '../../testing/render.js';

describe('Combobox', () => {
  const items = [
    { id: 'c1', label: 'Ada Lovelace' },
    { id: 'c2', label: 'Grace Hopper' },
  ];

  it('opens suggestions and reports the chosen id', async () => {
    const onSelectionChange = vi.fn();
    renderUi(
      <Combobox
        name="customer"
        label="Customer"
        items={items}
        selectedId={null}
        onSelectionChange={onSelectionChange}
        emptyText="None"
      />,
    );
    await userEvent.click(screen.getByRole('combobox', { name: 'Customer' }));
    await userEvent.click(await screen.findByRole('option', { name: 'Grace Hopper' }));
    expect(onSelectionChange).toHaveBeenCalledWith('c2');
  });

  it('shows the empty text when nothing matches', async () => {
    renderUi(
      <Combobox
        name="customer"
        label="Customer"
        items={[]}
        selectedId={null}
        onSelectionChange={vi.fn()}
        emptyText="No customers found."
      />,
    );
    await userEvent.click(screen.getByRole('combobox', { name: 'Customer' }));
    expect(await screen.findByText('No customers found.')).toBeInTheDocument();
  });
});
