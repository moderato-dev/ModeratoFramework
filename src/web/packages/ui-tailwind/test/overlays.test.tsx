import { Button, Dialog, Menu, Popover } from '@moderato-dev/ui-contracts';
import { fireEvent, screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { useState } from 'react';
import { describe, expect, it, vi } from 'vitest';
import { renderUi } from './render.js';

function DialogHarness({
  isDismissable = true,
  onOpenChange = vi.fn(),
}: {
  isDismissable?: boolean;
  onOpenChange?: (open: boolean) => void;
}) {
  const [isOpen, setOpen] = useState(false);
  return (
    <>
      <Button
        onPress={() => {
          setOpen(true);
        }}
      >
        Open
      </Button>
      <Dialog
        isOpen={isOpen}
        isDismissable={isDismissable}
        onOpenChange={(open) => {
          onOpenChange(open);
          setOpen(open);
        }}
        title="Close account?"
      >
        <p>Sure?</p>
      </Dialog>
    </>
  );
}

describe('Dialog', () => {
  it('opens as a modal named by its title', async () => {
    renderUi(<DialogHarness />);
    await userEvent.click(screen.getByRole('button', { name: 'Open' }));
    const dialog = screen.getByRole('dialog', { name: 'Close account?' });
    expect(dialog).toHaveAttribute('open');
    expect(dialog).toHaveAttribute('aria-modal', 'true');
  });

  it('closes with its close button', async () => {
    const onOpenChange = vi.fn();
    renderUi(<DialogHarness onOpenChange={onOpenChange} />);
    await userEvent.click(screen.getByRole('button', { name: 'Open' }));
    await userEvent.click(screen.getByRole('button', { name: 'Close' }));
    expect(onOpenChange).toHaveBeenCalledWith(false);
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  });

  it('closes on Escape unless it is not dismissable', async () => {
    const onOpenChange = vi.fn();
    renderUi(<DialogHarness isDismissable={false} onOpenChange={onOpenChange} />);
    await userEvent.click(screen.getByRole('button', { name: 'Open' }));
    fireEvent(screen.getByRole('dialog'), new Event('cancel', { cancelable: true }));
    expect(onOpenChange).not.toHaveBeenCalled();
    expect(screen.queryByRole('button', { name: 'Close' })).not.toBeInTheDocument();
  });
});

describe('Popover', () => {
  it('uses the native popover API, without JavaScript positioning', () => {
    renderUi(<Popover trigger="Help">Explanation</Popover>);
    const trigger = screen.getByRole('button', { name: 'Help' });
    const target = trigger.getAttribute('popovertarget');
    expect(target).toBeTruthy();
    expect(document.getElementById(target ?? '')).toHaveAttribute('popover', 'auto');
  });
});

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
    renderUi(<Menu label="Actions" onAction={vi.fn()} items={[{ id: 'export', label: 'Export', isDisabled: true }]} />);
    await userEvent.click(screen.getByRole('button', { name: /Actions/ }));
    expect(await screen.findByRole('menuitem', { name: 'Export' })).toHaveAttribute('aria-disabled', 'true');
  });
});
