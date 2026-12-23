import { Menu } from '@moderato-dev/ui-contracts/components';
import { screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { renderUi } from '../../testing/render.js';

describe('Menu', () => {
  it('opens a menu and reports the chosen action', async () => {
    const onAction = vi.fn();
    renderUi(
      <Menu
        label="Actions"
        onAction={onAction}
        items={[
          { id: 'rename', label: 'Rename' },
          { id: 'close', label: 'Close', tone: 'danger' },
        ]}
      />,
    );
    await userEvent.click(screen.getByRole('button', { name: /Actions/ }));
    await userEvent.click(await screen.findByRole('menuitem', { name: 'Close' }));
    expect(onAction).toHaveBeenCalledWith('close');
  });

  it('cannot choose a disabled item', async () => {
    renderUi(
      <Menu
        label="Actions"
        onAction={vi.fn()}
        items={[{ id: 'export', label: 'Export', isDisabled: true }]}
      />,
    );
    await userEvent.click(screen.getByRole('button', { name: /Actions/ }));
    expect(await screen.findByRole('menuitem', { name: 'Export' })).toHaveAttribute(
      'aria-disabled',
      'true',
    );
  });
});
